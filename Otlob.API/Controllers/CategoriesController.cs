namespace Otlob.API.Controllers
{
    public class CategoriesController(IUnitOfWork unitOfWork, ICatalogCache catalogCache) : BaseApiController
    {
        private IGenericRepository<Category> Categories => unitOfWork.Repository<Category>();

        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<NamedItemDto>>> GetCategories()
        {
            var categories = await Categories.GetAll();
            return Ok(categories.OrderBy(c => c.Name).Select(c => c.ToDto()).ToList());
        }

        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<NamedItemDto>> GetCategory(int id)
        {
            var category = await Categories.GetById(id);
            return category is null
                ? ProblemResult(StatusCodes.Status404NotFound, $"Category {id} was not found.")
                : Ok(category.ToDto());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        public async Task<ActionResult<NamedItemDto>> CreateCategory(NamedItemUpsertDto dto)
        {
            var name = dto.Name.Trim();
            if (await Categories.GetAnyByPredicate(c => c.Name == name) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, $"A category named '{name}' already exists.");

            var category = new Category { Name = name };
            await Categories.Add(category);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();

            return CreatedAtAction(nameof(GetCategory), new { id = category.Id }, category.ToDto());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<NamedItemDto>> UpdateCategory(int id, NamedItemUpsertDto dto)
        {
            var category = await Categories.GetById(id);
            if (category is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Category {id} was not found.");

            var name = dto.Name.Trim();
            if (await Categories.GetAnyByPredicate(c => c.Name == name && c.Id != id) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, $"A category named '{name}' already exists.");

            category.Name = name;
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
            return Ok(category.ToDto());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await Categories.GetById(id);
            if (category is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Category {id} was not found.");

            if (await unitOfWork.Repository<Product>().GetAnyByPredicate(p => p.CategoryId == id) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, "This category still has products. Move or delete them first.");

            Categories.Delete(category);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
            return NoContent();
        }
    }
}
