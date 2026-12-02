using System.ComponentModel.DataAnnotations;

namespace KopokopoSdk.Web.ViewModels
{
    public class StkPushViewModel : IValidatableObject
    {
        [Required, StringLength(50)]
        public string TillNumber { get; set; } = "";
        [Required, StringLength(100)]
        public string FirstName { get; set; } = "";
        [Required, StringLength(100)]
        public string LastName { get; set; } = "";
        [Required, RegularExpression(@"^\+254[0-9]{9}$", ErrorMessage = "Use +254 followed by nine digits.")]
        public string PhoneNumber { get; set; } = "";
        [EmailAddress, StringLength(254)]
        public string? Email { get; set; }
        public string Currency { get; private set; } = "KES";
        [Range(1, int.MaxValue, ErrorMessage = "Enter a positive whole amount in KES.")]
        public int Amount { get; set; }
        [Required, Url, StringLength(2048), RegularExpression(@"^https://[^\s]+$", ErrorMessage = "A public HTTPS callback URL is required.")]
        public string CallbackUrl { get; set; } = "";

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!Uri.TryCreate(CallbackUrl, UriKind.Absolute, out var callback) ||
                callback.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(callback.UserInfo))
                yield return new ValidationResult("Enter an absolute HTTPS callback URL without credentials.", new[] { nameof(CallbackUrl) });
        }
    }
}
