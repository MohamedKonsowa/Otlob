namespace Otlob.API.Controllers
{
    public class ProductsController(IUnitOfWork unitOfWork, ICatalogCache catalogCache, IFileStorage fileStorage) : BaseApiController
    {
        private const string PlaceholderImage = "images/products/placeholder.svg";

        private IGenericRepository<Product> Products => unitOfWork.Repository<Product>();

        // GET api/products?pageIndex=1&pageSize=10&sort=priceAsc&brandId=1&categoryId=2&minPrice=100&maxPrice=500&inStock=true&search=phone
        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet]
        public async Task<ActionResult<Pagination<ProductDto>>> GetProducts([FromQuery] ProductSpecParams specParams)
        {
            if (specParams.MinPrice > specParams.MaxPrice)
            {
                ModelState.AddModelError(nameof(specParams.MinPrice), "minPrice can't be more than maxPrice.");
                return ValidationProblem();
            }

            var products = await Products.GetAllWithSpecAsync(new ProductWithBrandAndCategorySpecification(specParams));
            var count = await Products.CountAsync(new ProductWithFilterForCountSpecification(specParams));

            var data = products.Select(p => p.ToDto(BaseUrl)).ToList();
            return Ok(new Pagination<ProductDto>(specParams.PageIndex, specParams.PageSize, count, data));
        }

        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProductDto>> GetProduct(int id)
        {
            var product = await Products.GetEntityWithSpecAsync(new ProductWithBrandAndCategorySpecification(id));
            if (product is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Product {id} was not found.");

            return Ok(product.ToDto(BaseUrl));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        public async Task<ActionResult<ProductDto>> CreateProduct(ProductUpsertDto dto)
        {
            var invalid = await ValidateBrandAndCategoryAsync(dto);
            if (invalid is not null) return invalid;

            var product = new Product();
            dto.Apply(product);

            await Products.Add(product);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();

            return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, await LoadDtoAsync(product.Id));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<ProductDto>> UpdateProduct(int id, ProductUpsertDto dto)
        {
            var product = await Products.GetById(id);
            if (product is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Product {id} was not found.");

            var invalid = await ValidateBrandAndCategoryAsync(dto);
            if (invalid is not null) return invalid;

            dto.Apply(product);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();

            return Ok(await LoadDtoAsync(id));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await Products.GetEntityWithSpecAsync(new ProductWithBrandAndCategorySpecification(id));
            if (product is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Product {id} was not found.");

            var uploadedFiles = product.Images.Select(i => i.Url).Append(product.ImageUrl).Distinct().ToList();

            // Past orders keep their own copy of the product, so deleting it doesn't change order history.
            // Its reviews, wishlist entries and images are deleted with it.
            Products.Delete(product);
            await unitOfWork.SaveChangesAsync();

            foreach (var file in uploadedFiles)
                await fileStorage.DeleteAsync(file);

            await catalogCache.InvalidateAsync();
            return NoContent();
        }

        // Upload a picture (JPEG, PNG, GIF or WebP, up to 5 MB) as multipart/form-data with a "file" field.
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("{id:int}/images")]
        [RequestSizeLimit(ImageFileInspector.MaxBytes + 64 * 1024)]
        public async Task<ActionResult<ProductDto>> UploadImage(int id, IFormFile file, [FromQuery] bool setAsMain = false)
        {
            var product = await Products.GetEntityWithSpecAsync(new ProductWithBrandAndCategorySpecification(id));
            if (product is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Product {id} was not found.");

            if (file.Length == 0 || file.Length > ImageFileInspector.MaxBytes)
                return ProblemResult(StatusCodes.Status400BadRequest, "The image must be between 1 byte and 5 MB.");

            await using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            stream.Position = 0;

            var extension = await ImageFileInspector.DetectExtensionAsync(stream);
            if (extension is null)
                return ProblemResult(StatusCodes.Status400BadRequest, "Only JPEG, PNG, GIF and WebP images are accepted.");

            var url = await fileStorage.SaveAsync(stream, "products", extension);
            product.Images.Add(new ProductImage { Url = url });

            // The first upload replaces the seeded placeholder automatically.
            if (setAsMain || product.ImageUrl.StartsWith("images/products/", StringComparison.Ordinal))
                product.ImageUrl = url;

            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
            return Ok(await LoadDtoAsync(id));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPut("{id:int}/images/{imageId:int}/main")]
        public async Task<ActionResult<ProductDto>> SetMainImage(int id, int imageId)
        {
            var product = await Products.GetEntityWithSpecAsync(new ProductWithBrandAndCategorySpecification(id));
            var image = product?.Images.FirstOrDefault(i => i.Id == imageId);
            if (product is null || image is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Image {imageId} of product {id} was not found.");

            product.ImageUrl = image.Url;
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
            return Ok(await LoadDtoAsync(id));
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{id:int}/images/{imageId:int}")]
        public async Task<ActionResult<ProductDto>> DeleteImage(int id, int imageId)
        {
            var product = await Products.GetEntityWithSpecAsync(new ProductWithBrandAndCategorySpecification(id));
            var image = product?.Images.FirstOrDefault(i => i.Id == imageId);
            if (product is null || image is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Image {imageId} of product {id} was not found.");

            product.Images.Remove(image);
            if (product.ImageUrl == image.Url)
                product.ImageUrl = product.Images.OrderBy(i => i.Id).FirstOrDefault()?.Url ?? PlaceholderImage;

            await unitOfWork.SaveChangesAsync();
            await fileStorage.DeleteAsync(image.Url);
            await catalogCache.InvalidateAsync();
            return Ok(await LoadDtoAsync(id));
        }

        private async Task<ProductDto> LoadDtoAsync(int id)
            => (await Products.GetEntityWithSpecAsync(new ProductWithBrandAndCategorySpecification(id)))!.ToDto(BaseUrl);

        private async Task<ActionResult?> ValidateBrandAndCategoryAsync(ProductUpsertDto dto)
        {
            if (await unitOfWork.Repository<Brand>().GetById(dto.BrandId) is null)
                ModelState.AddModelError(nameof(dto.BrandId), $"Brand {dto.BrandId} does not exist.");

            if (await unitOfWork.Repository<Category>().GetById(dto.CategoryId) is null)
                ModelState.AddModelError(nameof(dto.CategoryId), $"Category {dto.CategoryId} does not exist.");

            return ModelState.IsValid ? null : ValidationProblem();
        }
    }
}
