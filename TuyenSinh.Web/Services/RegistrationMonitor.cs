using System.Security.Claims;

namespace TuyenSinh.Web.Services;

/// <summary>Only aggregate outcomes. No request data, identifiers or secrets enter the counter API.</summary>
internal enum RegistrationEvent
{
    InvitationRejected, OtpRejected, LookupRejected, Activated, Reopened, RateLimited
}

internal readonly record struct RegistrationCounts(
    long Invitation, long Otp, long Lookup, long Activated, long Reopened, long Limited)
{
    internal long Failures => Invitation + Otp + Lookup;

    internal RegistrationCounts Increment(RegistrationEvent outcome) => outcome switch
    {
        RegistrationEvent.InvitationRejected => this with { Invitation = Invitation + 1 },
        RegistrationEvent.OtpRejected => this with { Otp = Otp + 1 },
        RegistrationEvent.LookupRejected => this with { Lookup = Lookup + 1 },
        RegistrationEvent.Activated => this with { Activated = Activated + 1 },
        RegistrationEvent.Reopened => this with { Reopened = Reopened + 1 },
        RegistrationEvent.RateLimited => this with { Limited = Limited + 1 },
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    public static RegistrationCounts operator +(RegistrationCounts x, RegistrationCounts y) =>
        new(x.Invitation + y.Invitation, x.Otp + y.Otp, x.Lookup + y.Lookup,
            x.Activated + y.Activated, x.Reopened + y.Reopened, x.Limited + y.Limited);
}

internal sealed record RegistrationSnapshot(DateTimeOffset At, RegistrationCounts Recent,
    RegistrationCounts Previous, RegistrationCounts Earlier, RegistrationCounts Unassigned)
{
    internal const int Threshold = 5;
    internal RegistrationCounts Total => Recent + Previous + Earlier;
    internal bool Alert => Recent.Failures >= Threshold;
    internal bool PortalAlert => Unassigned.Limited > 0 || Unassigned.Otp >= Threshold;
}

/// <summary>One circular buffer per active intake. Buckets cover the current second
/// and 899 preceding seconds. The three five-minute bands never overlap.</summary>
public sealed class RegistrationMonitor(TimeProvider clock)
{
    private const int BandSeconds = 300;
    private const int Capacity = 3 * BandSeconds;
    private readonly object gate = new();
    private readonly List<Window> windows = [];
    private readonly Window unassigned = new(-1);

    private readonly record struct Bucket(long Second, RegistrationCounts Counts);

    private sealed class Window(int id)
    {
        internal int Id { get; } = id;
        internal long Last { get; private set; }
        private readonly Bucket[] ring = new Bucket[Capacity];

        internal void Add(long second, RegistrationEvent outcome)
        {
            int index = (int)(second % Capacity);
            ref var bucket = ref ring[index];
            RegistrationCounts counts = bucket.Second == second ? bucket.Counts : default;
            bucket = new(second, counts.Increment(outcome));
            Last = second;
        }

        internal RegistrationCounts Read(long now, int band)
        {
            long end = now - band * BandSeconds;
            RegistrationCounts total = default;
            for (long t = end; t > end - BandSeconds && t >= 0; t--)
            {
                ref var bucket = ref ring[(int)(t % Capacity)];
                if (bucket.Second == t) total += bucket.Counts;
            }
            return total;
        }
    }

    // Call only with a store-resolved intake or a challenge's server-side intake.
    internal void Record(int? intake, RegistrationEvent outcome)
    {
        lock (gate)
        {
            long now = clock.GetUtcNow().ToUnixTimeSeconds();
            if (intake is not int id)
            {
                unassigned.Add(now, outcome);
                return;
            }
            var window = windows.Find(w => w.Id == id);
            if (window is null)
            {
                windows.RemoveAll(w => now - w.Last >= Capacity);
                window = new(id);
                windows.Add(window);
            }
            window.Add(now, outcome);
        }
    }

    // The limiter runs before the handler checks the form. Never read or trust the
    // posted intake here. Endpoint metadata also covers alternate route casing.
    internal void RejectedByLimiter(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<CandidatePortalEndpoint>() is not null)
            Record(null, RegistrationEvent.RateLimited);
    }

    internal RegistrationSnapshot Read(ClaimsPrincipal actor, DemoAccounts accounts, int intake)
    {
        accounts.RequireAdmin(actor);
        accounts.RequireIntake(actor, intake);
        lock (gate)
        {
            var at = clock.GetUtcNow();
            long now = at.ToUnixTimeSeconds();
            var window = windows.Find(w => w.Id == intake);
            return new(at, window?.Read(now, 0) ?? default, window?.Read(now, 1) ?? default,
                window?.Read(now, 2) ?? default, unassigned.Read(now, 0));
        }
    }
}

internal sealed class CandidatePortalEndpoint { }
