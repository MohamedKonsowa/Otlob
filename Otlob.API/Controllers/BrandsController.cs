namespace Otlob.API.Controllers
{
    public class BrandsController(IUnitOfWork unitOfWork, ICatalogCache catalogCache) : BaseApiController
    {
        private IGenericRepository<Brand> Brands => unitOfWork.Repository<Brand>();

        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<NamedItemDto>>> GetBrands()
        {
            var brands = await Brands.GetAll();
            return Ok(brands.OrderBy(b => b.Name).Select(b => b.ToDto()).ToList());
        }

        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<NamedItemDto>> GetBrand(int id)
        {
            var brand = await Brands.GetById(id);
            return brand is null
                ? ProblemResult(StatusCodes.Status404NotFound, $"Brand {id} was not found.")
                : Ok(brand.ToDto());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        public async Task<ActionResult<NamedItemDto>> CreateBrand(NamedItemUpsertDto dto)
        {
            var name = dto.Name.Trim();
            if (await Brands.GetAnyByPredicate(b => b.Name == name) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, $"A brand named '{name}' already exists.");

            var brand = new Brand { Name = name };
            await Brands.Add(brand);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();

            return CreatedAtAction(nameof(GetBrand), new { id = brand.Id }, brand.ToDto());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<NamedItemDto>> UpdateBrand(int id, NamedItemUpsertDto dto)
        {
            var brand = await Brands.GetById(id);
            if (brand is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Brand {id} was not found.");

            var name = dto.Name.Trim();
            if (await Brands.GetAnyByPredicate(b => b.Name == name && b.Id != id) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, $"A brand named '{name}' already exists.");

            brand.Name = name;
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
            return Ok(brand.ToDto());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteBrand(int id)
        {
            var brand = await Brands.GetById(id);
            if (brand is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Brand {id} was not found.");

            if (await unitOfWork.Repository<Product>().GetAnyByPredicate(p => p.BrandId == id) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, "This brand still has products. Move or delete them first.");

            Brands.Delete(brand);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
            return NoContent();
        }
    }
}
