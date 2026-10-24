using FS.Wheel.Core.Domain;

namespace FS.Wheel.Core.Identity;

public interface IPasswordService
{
    string Hash(User user, string password);
    bool Verify(User user, string password);
}

public interface IAccountService
{
    Task<User?> AuthenticateAsync(string email, string password, CancellationToken cancellationToken);
    Task<User> RegisterAsync(string name, string email, string password, SystemRole role, CancellationToken cancellationToken);
    Task BootstrapAsync(string? email, string? password, CancellationToken cancellationToken);
    Task<User?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccountView>> ListAsync(CancellationToken cancellationToken);
    Task ChangePasswordAsync(Guid id, string currentPassword, string newPassword, CancellationToken cancellationToken);
    Task UpdateAccessAsync(Guid id, SystemRole? role, bool? active, CancellationToken cancellationToken);
    Task ResetPasswordAsync(Guid id, string password, CancellationToken cancellationToken);
}

public sealed record AccountView(Guid Id, string DisplayName, string Email, string Role, bool IsActive, bool MustChangePassword);

public sealed class AccountException(string code, string message, int status = 400) : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
}
