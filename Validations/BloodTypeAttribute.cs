namespace Clinic_Management_System.Validations
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, AllowMultiple = false)]
    public class BloodTypeAttribute : ValidationAttribute, IClientModelValidator
    {
        private const string Pattern = @"^(A|B|AB|O)[+-]$";

        private static readonly HashSet<string> AllowedTypes = new(StringComparer.Ordinal)
        {
            "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-"
        };

        public BloodTypeAttribute()
            : base("Invalid blood type. Allowed values: A+, A-, B+, B-, AB+, AB-, O+, O-.")
        {
        }
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is null)
                return ValidationResult.Success;

            if (value is not string bloodType)
                return new ValidationResult(FormatErrorMessage(validationContext.DisplayName));

            if (string.IsNullOrWhiteSpace(bloodType))
                return ValidationResult.Success;

            return AllowedTypes.Contains(bloodType.Trim())
                ? ValidationResult.Success
                : new ValidationResult(FormatErrorMessage(validationContext.DisplayName));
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
