using EIWAMS.Application.Constants;
using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Identity;
using FluentValidation;

namespace EIWAMS.Application.Validators;

internal static class Rules
{
    public static IRuleBuilderOptions<T, string?> OneOf<T>(this IRuleBuilder<T, string?> rule, IReadOnlyCollection<string> values, string name)
        => rule.Must(v => v is not null && values.Contains(v, StringComparer.Ordinal))
            .WithMessage($"'{name}' must be one of: {string.Join(", ", values)}.");

    public static IRuleBuilderOptions<T, string?> RequiredText<T>(this IRuleBuilder<T, string?> rule, string name, int maxLength)
        => rule.Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage($"'{name}' is required.")
            .MaximumLength(maxLength).WithMessage($"'{name}' must be {maxLength} characters or fewer.");

    public static IRuleBuilderOptions<T, byte[]?> RequiredVersion<T>(this IRuleBuilder<T, byte[]?> rule)
        => rule.Must(v => v is { Length: 8 }).WithMessage("'version' is required (base64 rowversion).");
}

public sealed class UpdateMyProfileRequestValidator : AbstractValidator<UpdateMyProfileRequest>
{
    private const string PhonePattern = @"^\+?[0-9][0-9 -]{6,19}$";

    public UpdateMyProfileRequestValidator()
    {
        RuleFor(x => x.MobileNumber).Matches(PhonePattern).When(x => x.MobileNumber is not null);
        RuleFor(x => x.EmergencyContactNumber).Matches(PhonePattern).When(x => x.EmergencyContactNumber is not null);
        RuleFor(x => x.Address).MaximumLength(400);
        RuleFor(x => x.EmergencyContactName).MaximumLength(150);
        RuleFor(x => x.BloodGroup).Must(v => v is null || LookupValues.BloodGroups.Contains(v, StringComparer.Ordinal))
            .WithMessage("'bloodGroup' must be a supported blood group or null.");
    }
}

public sealed class CreateCardRequestRequestValidator : AbstractValidator<CreateCardRequestRequest>
{
    public CreateCardRequestRequestValidator()
    {
        RuleFor(x => x.EmployeeId).GreaterThan(0).When(x => x.EmployeeId.HasValue)
            .WithMessage("'employeeId' must be positive.");
        RuleFor(x => x.RequestType).OneOf(LookupValues.CardRequestTypesOffered, "requestType");
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.Reason).Must(x => !string.IsNullOrWhiteSpace(x) && x.Trim().Length >= 5)
            .When(x => x.RequestType == "Lost").WithMessage("'reason' must be 5-500 characters for Lost requests.");
        RuleFor(x => x.Reason).OneOf(LookupValues.DamagedReasons, "reason")
            .When(x => x.RequestType == "Damaged");
        RuleFor(x => x.MobileNumber).RequiredText("mobileNumber", 20)
            .Matches(@"^\+?[0-9][0-9 -]{6,19}$").WithMessage("'mobileNumber' has an invalid format.");
        RuleFor(x => x.Address).RequiredText("address", 400);
        RuleFor(x => x.BloodGroup).OneOf(LookupValues.BloodGroups, "bloodGroup");
        RuleFor(x => x.EmergencyContactName).RequiredText("emergencyContactName", 150);
        RuleFor(x => x.EmergencyContactNumber).RequiredText("emergencyContactNumber", 20)
            .Matches(@"^\+?[0-9][0-9 -]{6,19}$").WithMessage("'emergencyContactNumber' has an invalid format.");
        RuleFor(x => x).Must(x => (string.IsNullOrWhiteSpace(x.PhotoBase64) && string.IsNullOrWhiteSpace(x.PhotoContentType))
                                 || (!string.IsNullOrWhiteSpace(x.PhotoBase64) && !string.IsNullOrWhiteSpace(x.PhotoContentType)))
            .WithMessage("'photoBase64' and 'photoContentType' must be supplied together.");
        RuleFor(x => x).Must(ValidPhoto).WithMessage("Photo must be valid JPEG or PNG base64 data up to 1 MB.");
    }

    private static bool ValidPhoto(CreateCardRequestRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PhotoBase64) && string.IsNullOrWhiteSpace(request.PhotoContentType))
            return true;

        // A half-supplied pair is reported by the pairing rule above.
        if (string.IsNullOrWhiteSpace(request.PhotoBase64) || string.IsNullOrWhiteSpace(request.PhotoContentType))
            return true;

        string value = request.PhotoBase64!.Trim();
        int comma = value.IndexOf(',');
        if (value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0)
            value = value[(comma + 1)..];
        try
        {
            byte[] bytes = Convert.FromBase64String(value);
            if (bytes.Length is < 1 or > 1_048_576)
                return false;
            return request.PhotoContentType switch
            {
                "image/jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
                "image/png" => bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
                _ => false
            };
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class CardRequestDecisionRequestValidator : AbstractValidator<CardRequestDecisionRequest>
{
    public CardRequestDecisionRequestValidator()
    {
        RuleFor(x => x.Action).OneOf(LookupValues.CardRequestActions, "action");
        RuleFor(x => x.Comments).MaximumLength(1000);
        RuleFor(x => x.Comments).Must(c => !string.IsNullOrWhiteSpace(c)).When(x => x.Action == "Reject")
            .WithMessage("'comments' are required when rejecting.");
        RuleFor(x => x.Version).RequiredVersion();
    }
}
