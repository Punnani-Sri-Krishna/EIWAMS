using EIWAMS.Application.Models.DTOs.Cards;
using EIWAMS.Application.Models.DTOs.Identity;
using EIWAMS.Application.Validators;

namespace EIWAMS.Tests.Unit;

public class ValidatorTests
{
    private static CreateCardRequestRequest ValidCardRequest(string type, string? reason) => new()
    {
        RequestType = type,
        Reason = reason,
        MobileNumber = "+1 555 555 5555",
        Address = "Somewhere",
        BloodGroup = "O+",
        EmergencyContactName = "Contact",
        EmergencyContactNumber = "+1 555 555 5556",
    };

    [Fact]
    public void CardRequest_RejectsInvalidReasonAndPhotoMetadata()
    {
        CreateCardRequestRequest request = ValidCardRequest("Lost", "lost");
        request.PhotoBase64 = Convert.ToBase64String([1, 2, 3]);
        request.PhotoContentType = "image/jpeg";
        Assert.False(new CreateCardRequestRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void CardRequest_ValidatesDamagedReasonAndPhotoSignature()
    {
        CreateCardRequestRequest request = ValidCardRequest("Damaged", "Broken");
        request.PhotoBase64 = Convert.ToBase64String([0xFF, 0xD8, 0xFF]);
        request.PhotoContentType = "image/jpeg";
        Assert.True(new CreateCardRequestRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData("New", null, true)]
    [InlineData("Lost", "Lost on the metro", true)]
    [InlineData("Damaged", "Melted", false)]
    [InlineData("Replacement", null, false)]
    [InlineData("Temporary", null, false)]
    public void CardRequest_OnlyOfferedTypesAndReasonsAccepted(string type, string? reason, bool valid)
        => Assert.Equal(valid, new CreateCardRequestRequestValidator().Validate(ValidCardRequest(type, reason)).IsValid);

    [Fact]
    public void CardRequest_PhotoContentTypeWithoutDataFails()
    {
        CreateCardRequestRequest request = ValidCardRequest("New", null);
        request.PhotoContentType = "image/png";
        Assert.False(new CreateCardRequestRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData("Reject", null, false)]
    [InlineData("Reject", "  ", false)]
    [InlineData("Reject", "Photo is not clear", true)]
    [InlineData("Approve", null, true)]
    [InlineData("Verify", null, true)]
    [InlineData("MarkPrinted", null, true)]
    [InlineData("Issue", null, true)]
    [InlineData("Escalate", "x", false)]
    public void CardRequestDecision_ActionAndRejectCommentsValidated(string action, string? comments, bool valid)
    {
        var request = new CardRequestDecisionRequest { Action = action, Comments = comments, Version = [1, 2, 3, 4, 5, 6, 7, 8] };
        Assert.Equal(valid, new CardRequestDecisionRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void CardRequestDecision_VersionRequired()
        => Assert.False(new CardRequestDecisionRequestValidator().Validate(new CardRequestDecisionRequest { Action = "Approve" }).IsValid);

    [Theory]
    [InlineData("+91 98450 12345", "B+", true)]
    [InlineData("call me", "B+", false)]
    [InlineData("+91 98450 12345", "Z+", false)]
    [InlineData(null, null, true)]
    public void UpdateMyProfile_PhoneAndBloodGroupValidated(string? mobile, string? bloodGroup, bool valid)
    {
        var request = new UpdateMyProfileRequest { MobileNumber = mobile, BloodGroup = bloodGroup };
        Assert.Equal(valid, new UpdateMyProfileRequestValidator().Validate(request).IsValid);
    }
}