namespace Otlob.API.Controllers.Dtos.AccountDtos
{
    // Used for the user's saved address and for an order's shipping address.
    public class AddressDto
    {
        [Required, StringLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string LastName { get; set; } = string.Empty;

        [Required, StringLength(200)]
        public string Street { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string City { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Country { get; set; } = string.Empty;
    }
}
