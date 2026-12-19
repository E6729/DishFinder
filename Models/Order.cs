using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace DishFinder.Models
{
    public class Order
    {
        private const string CodeLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string CodeDigits = "0123456789";

        public int Id { get; set; }

        [Required, StringLength(6)]
        public string OrderCode { get; set; } = "";

        public string? CustomerName { get; set; } = "";
        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public string? Status { get; set; } = "Pending";
        public List<OrderItem> OrderItems { get; set; } = new();
        public Guid CheckoutId { get; set; }        // same value for every order from one checkout
        public string? CustomerId { get; set; }     // the user's Identity id
        public string CustomerPhone { get; set; } = "";
        public int StallId { get; set; }            // which stall this order is for
        public Stall? Stall { get; set; }

        // No setter, so EF doesn't make a column for it:
        public decimal Total => OrderItems.Sum(i => i.UnitPrice * i.Quantity);

        /// <summary>
        /// Generates a 6-character code: 3 uppercase letters followed by 3 digits (e.g. GSN482).
        /// </summary>
        public static string GenerateCode()
        {
            Span<char> buffer = stackalloc char[6];
            for (var i = 0; i < 3; i++)
            {
                buffer[i] = CodeLetters[RandomNumberGenerator.GetInt32(CodeLetters.Length)];
            }
            for (var i = 3; i < 6; i++)
            {
                buffer[i] = CodeDigits[RandomNumberGenerator.GetInt32(CodeDigits.Length)];
            }
            return new string(buffer);
        }
    }
}
