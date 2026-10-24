namespace FS.Wheel.Core.Domain;

public sealed class ReleaseRound
{
    public const int DefaultSpinDurationMs = 5000;
    public const int MinimumSpinDurationMs = 1000;
    public const int MaximumSpinDurationMs = 15000;

    private ReleaseRound()
    {
    }

    public ReleaseRound(
        Guid id,
        Guid productSpaceId,
        int sequence,
        char requiredLetter,
        string? prompt,
        int spinDurationMs,
        DateTimeOffset? deadlineAtUtc,
        DateTimeOffset createdAtUtc)
    {
        Id = DomainGuard.NotEmpty(id, nameof(id));
        ProductSpaceId = DomainGuard.NotEmpty(productSpaceId, nameof(productSpaceId));

        if (sequence <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sequence),
                "The sequence must be positive.");
        }

        Sequence = sequence;
        RequiredLetter = ValidateRequiredLetter(requiredLetter);
        Prompt = NormalizePrompt(prompt);
        Status = RoundStatus.Draft;
        StateVersion = 1;
        SpinDurationMs = ValidateSpinDuration(spinDurationMs);
        DeadlineAtUtc = ValidateDeadline(deadlineAtUtc);
        CreatedAtUtc = DomainGuard.Utc(createdAtUtc, nameof(createdAtUtc));
        UpdatedAtUtc = CreatedAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid ProductSpaceId { get; private set; }

    public int Sequence { get; private set; }

    public char RequiredLetter { get; private set; }

    public string? Prompt { get; private set; }

    public RoundStatus Status { get; private set; }

    public long StateVersion { get; private set; }

    public int SpinDurationMs { get; private set; }

    public DateTimeOffset? DeadlineAtUtc { get; private set; }

    public DateTimeOffset? OpenedAtUtc { get; private set; }

    public DateTimeOffset? LockedAtUtc { get; private set; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? SpinEndsAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public DateTimeOffset? CancelledAtUtc { get; private set; }

    public Guid? SelectedSubmissionId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public bool Configure(
        char requiredLetter,
        string? prompt,
        int spinDurationMs,
        DateTimeOffset? deadlineAtUtc,
        DateTimeOffset updatedAtUtc)
    {
        EnsureStatus(RoundStatus.Draft, "configure");
        var normalizedPrompt = NormalizePrompt(prompt);
        var validatedLetter = ValidateRequiredLetter(requiredLetter);
        var validatedDuration = ValidateSpinDuration(spinDurationMs);
        var validatedDeadline = ValidateDeadline(deadlineAtUtc);
        if (RequiredLetter == validatedLetter
            && string.Equals(Prompt, normalizedPrompt, StringComparison.Ordinal)
            && SpinDurationMs == validatedDuration
            && DeadlineAtUtc == validatedDeadline)
        {
            return false;
        }

        RequiredLetter = validatedLetter;
        Prompt = normalizedPrompt;
        SpinDurationMs = validatedDuration;
        DeadlineAtUtc = validatedDeadline;
        AdvanceStateVersion(updatedAtUtc);
        return true;
    }

    public void Open(DateTimeOffset openedAtUtc)
    {
        EnsureStatus(RoundStatus.Draft, "open");
        var now = DomainGuard.Utc(openedAtUtc, nameof(openedAtUtc));
        Status = RoundStatus.Open;
        OpenedAtUtc = now;
        AdvanceStateVersion(now);
    }

    public void Lock(DateTimeOffset lockedAtUtc)
    {
        EnsureStatus(RoundStatus.Open, "lock");
        var now = DomainGuard.Utc(lockedAtUtc, nameof(lockedAtUtc));
        Status = RoundStatus.Locked;
        LockedAtUtc = now;
        AdvanceStateVersion(now);
    }

    public void Cancel(DateTimeOffset cancelledAtUtc)
    {
        if (Status is not (RoundStatus.Draft or RoundStatus.Open or RoundStatus.Locked))
        {
            throw new RoundStateTransitionException(
                $"A round in state {Status} cannot be cancelled.");
        }

        var now = DomainGuard.Utc(cancelledAtUtc, nameof(cancelledAtUtc));
        Status = RoundStatus.Cancelled;
        CancelledAtUtc = now;
        AdvanceStateVersion(now);
    }

    public void StartDraw(Guid selectedSubmissionId, DateTimeOffset startedAtUtc)
    {
        if (Status is not (RoundStatus.Open or RoundStatus.Locked))
        {
            throw new RoundStateTransitionException(
                $"A round in state {Status} cannot start a draw.");
        }

        var now = DomainGuard.Utc(startedAtUtc, nameof(startedAtUtc));
        SelectedSubmissionId = DomainGuard.NotEmpty(
            selectedSubmissionId,
            nameof(selectedSubmissionId));
        if (Status == RoundStatus.Open)
        {
            LockedAtUtc = now;
        }
        Status = RoundStatus.Spinning;
        StartedAtUtc = now;
        SpinEndsAtUtc = now.AddMilliseconds(SpinDurationMs);
        AdvanceStateVersion(now);
    }

    public bool CompleteDraw(DateTimeOffset completedAtUtc)
    {
        EnsureStatus(RoundStatus.Spinning, "complete the draw");
        var now = DomainGuard.Utc(completedAtUtc, nameof(completedAtUtc));
        if (SpinEndsAtUtc is null || now < SpinEndsAtUtc.Value)
        {
            return false;
        }

        Status = RoundStatus.Completed;
        CompletedAtUtc = now;
        AdvanceStateVersion(now);
        return true;
    }

    public void AdvanceStateVersion(DateTimeOffset updatedAtUtc)
    {
        var now = DomainGuard.Utc(updatedAtUtc, nameof(updatedAtUtc));
        checked
        {
            StateVersion++;
        }
        UpdatedAtUtc = now;
    }

    private void EnsureStatus(RoundStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new RoundStateTransitionException(
                $"A round in state {Status} cannot {action}; expected {expected}.");
        }
    }

    private static char ValidateRequiredLetter(char requiredLetter)
    {
        if (requiredLetter is < 'A' or > 'Z')
        {
            throw new ArgumentOutOfRangeException(
                nameof(requiredLetter),
                "The required letter must be an uppercase ASCII letter from A to Z.");
        }

        return requiredLetter;
    }

    private static int ValidateSpinDuration(int spinDurationMs)
    {
        if (spinDurationMs is < MinimumSpinDurationMs or > MaximumSpinDurationMs)
        {
            throw new ArgumentOutOfRangeException(
                nameof(spinDurationMs),
                $"The spin duration must be between {MinimumSpinDurationMs} and {MaximumSpinDurationMs} milliseconds.");
        }

        return spinDurationMs;
    }

    private static string? NormalizePrompt(string? prompt)
    {
        var normalized = string.IsNullOrWhiteSpace(prompt) ? null : prompt.Trim();
        return DomainGuard.Optional(normalized, 500, nameof(prompt));
    }

    private static DateTimeOffset? ValidateDeadline(DateTimeOffset? deadlineAtUtc)
    {
        return deadlineAtUtc is null
            ? null
            : DomainGuard.Utc(deadlineAtUtc.Value, nameof(deadlineAtUtc));
    }

}
