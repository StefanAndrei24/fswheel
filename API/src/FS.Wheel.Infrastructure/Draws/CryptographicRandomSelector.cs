using System.Security.Cryptography;
using FS.Wheel.Core.Draws;

namespace FS.Wheel.Infrastructure.Draws;

internal sealed class CryptographicRandomSelector : IRandomSelector
{
    public int SelectIndex(int candidateCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(candidateCount);

        return RandomNumberGenerator.GetInt32(candidateCount);
    }
}
