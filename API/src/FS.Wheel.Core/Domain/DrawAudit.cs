namespace FS.Wheel.Core.Domain;

public sealed class DrawAudit
{
    private DrawAudit()
    {
    }

    public DrawAudit(
        Guid roundId,
        int candidateCount,
        string algorithmVersion,
        string candidateSetHash,
        int selectionIndex,
        DateTimeOffset createdAtUtc)
    {
        RoundId = DomainGuard.NotEmpty(roundId, nameof(roundId));

        if (candidateCount < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(candidateCount),
                "At least two candidates are required.");
        }

        if (selectionIndex < 0 || selectionIndex >= candidateCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(selectionIndex),
                "The selection index must identify one of the candidates.");
        }

        CandidateCount = candidateCount;
        AlgorithmVersion = DomainGuard.Required(
            algorithmVersion,
            64,
            nameof(algorithmVersion));
        CandidateSetHash = DomainGuard.Required(
            candidateSetHash,
            128,
            nameof(candidateSetHash));
        SelectionIndex = selectionIndex;
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
    }

    public Guid RoundId { get; private set; }

    public int CandidateCount { get; private set; }

    public string AlgorithmVersion { get; private set; } = string.Empty;

    public string CandidateSetHash { get; private set; } = string.Empty;

    public int SelectionIndex { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
}
