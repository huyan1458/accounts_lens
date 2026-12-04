namespace AccountsLens.Contracts.Auth;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmNewPassword)
{
    public override string ToString() => nameof(ChangePasswordRequest);
}
