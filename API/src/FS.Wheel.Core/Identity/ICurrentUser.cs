namespace FS.Wheel.Core.Identity;

public interface ICurrentUser
{
    CurrentUserIdentity? Identity { get; }
}
