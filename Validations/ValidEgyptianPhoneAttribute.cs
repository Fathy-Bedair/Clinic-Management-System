using System.Text.RegularExpressions;

namespace Clinic_Management_System.Validations
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, AllowMultiple = false)]
    public partial class ValidEgyptianPhoneAttribute : ValidationAttribute, IClientModelValidator
    {
        private const string Pattern = @"^(\+201|01|00201)[0125][0-9]{8}$";

        [GeneratedRegex(Pattern, RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
        private static partial Regex EgyptianPhoneRegex();

        public ValidEgyptianPhoneAttribute()
            : base("The phone number is incorrect. It must consist of 11 digits and start with 010, 011, 012, or 015.")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is null)
                return ValidationResult.Success;

            var phoneNumber = value.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return ValidationResult.Success;

            if (!EgyptianPhoneRegex().IsMatch(phoneNumber))
            {
                return new ValidationResult(FormatErrorMessage(validationContext.DisplayName));
            }

            return ValidationResult.Success;
        }

        public void AddValidation(ClientModelValidationContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            MergeAttribute(context.Attributes, "data-val", "true");
            MergeAttribute(context.Attributes, "data-val-regex", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
            MergeAttribute(context.Attributes, "data-val-regex-pattern", Pattern);
        }

        private static void MergeAttribute(IDictionary<string, string> attributes, string key, string value)
        {
            if (!attributes.ContainsKey(key))
                attributes.Add(key, value);
        }
    }
}