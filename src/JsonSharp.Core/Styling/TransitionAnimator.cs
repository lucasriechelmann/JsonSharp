namespace JsonSharp.Core.Styling;

/// <summary>
/// Tracks smooth cubic ease-out transitions for UiStyle properties (background, color,
/// opacity, borderRadius, width) and Toggle knob positions. Runs at 60fps only while active.
/// </summary>
public sealed class TransitionAnimator
{
    private sealed class ActiveTrack<T>
    {
        public required T From { get; set; }
        public required T To { get; set; }
        public float Elapsed { get; set; }
        public float Duration { get; set; }

        public float Progress => Duration <= 0.0001f ? 1f : Math.Clamp(Elapsed / Duration, 0f, 1f);
        public float Eased
        {
            get
            {
                var p = Progress;
                var inv = 1f - p;
                return 1f - inv * inv * inv; // cubic ease-out
            }
        }
        public bool Done => Elapsed >= Duration;
    }

    private sealed class KeyframeClock
    {
        public float Elapsed { get; set; }
        public float Duration { get; set; }
        public bool Loop { get; set; }
        public bool Done => !Loop && Elapsed >= Duration;
        public float Normalized => Duration <= 0.0001f ? 1f : (Loop ? (Elapsed % Duration) / Duration : Math.Clamp(Elapsed / Duration, 0f, 1f));
    }

    private readonly Dictionary<(string NodeId, string Prop), ActiveTrack<UiColor>> _colorTracks = new();
    private readonly Dictionary<(string NodeId, string Prop), ActiveTrack<float>> _floatTracks = new();
    private readonly Dictionary<(string NodeId, string AnimName), KeyframeClock> _keyframeClocks = new();

    public bool HasActiveAnimations => _colorTracks.Count > 0 || _floatTracks.Count > 0 || _keyframeClocks.Values.Any(c => !c.Done);

    public UiStyle EvaluateKeyframe(string nodeId, KeyframeAnimation anim, UiStyle baseStyle)
    {
        var key = (nodeId, anim.Name);
        var durationSec = MathF.Max(0.016f, anim.DurationMs / 1000f);
        if (!_keyframeClocks.TryGetValue(key, out var clock))
        {
            clock = new KeyframeClock { Elapsed = 0f, Duration = durationSec, Loop = anim.Loop };
            _keyframeClocks[key] = clock;
        }
        else
        {
            clock.Duration = durationSec;
            clock.Loop = anim.Loop;
        }

        return anim.ApplyAt(baseStyle, clock.Normalized);
    }

    public UiColor AnimateColor(string nodeId, string prop, UiColor target, float durationMs)
    {
        if (durationMs <= 0f)
        {
            _colorTracks.Remove((nodeId, prop));
            return target;
        }

        var key = (nodeId, prop);
        if (!_colorTracks.TryGetValue(key, out var track))
        {
            _colorTracks[key] = new ActiveTrack<UiColor> { From = target, To = target, Elapsed = durationMs / 1000f, Duration = durationMs / 1000f };
            return target;
        }

        if (track.To != target)
        {
            var current = LerpColor(track.From, track.To, track.Eased);
            track.From = current;
            track.To = target;
            track.Elapsed = 0f;
            track.Duration = durationMs / 1000f;
        }

        return LerpColor(track.From, track.To, track.Eased);
    }

    public float AnimateFloat(string nodeId, string prop, float target, float durationMs)
    {
        if (durationMs <= 0f)
        {
            _floatTracks.Remove((nodeId, prop));
            return target;
        }

        var key = (nodeId, prop);
        if (!_floatTracks.TryGetValue(key, out var track))
        {
            _floatTracks[key] = new ActiveTrack<float> { From = target, To = target, Elapsed = durationMs / 1000f, Duration = durationMs / 1000f };
            return target;
        }

        if (MathF.Abs(track.To - target) > 0.0001f)
        {
            var current = Lerp(track.From, track.To, track.Eased);
            track.From = current;
            track.To = target;
            track.Elapsed = 0f;
            track.Duration = durationMs / 1000f;
        }

        return Lerp(track.From, track.To, track.Eased);
    }

    public (bool AnyRunning, bool LayoutAffected) Advance(float deltaSeconds)
    {
        bool anyRunning = false;
        bool layoutAffected = false;

        foreach (var kv in _colorTracks)
        {
            if (!kv.Value.Done)
            {
                kv.Value.Elapsed = MathF.Min(kv.Value.Duration, kv.Value.Elapsed + deltaSeconds);
                anyRunning = true;
            }
        }

        foreach (var kv in _floatTracks)
        {
            if (!kv.Value.Done)
            {
                kv.Value.Elapsed = MathF.Min(kv.Value.Duration, kv.Value.Elapsed + deltaSeconds);
                anyRunning = true;
                if (kv.Key.Prop is "width" or "height")
                    layoutAffected = true;
            }
        }

        foreach (var kv in _keyframeClocks)
        {
            var clock = kv.Value;
            if (!clock.Done)
            {
                clock.Elapsed += deltaSeconds;
                if (!clock.Loop && clock.Elapsed > clock.Duration)
                    clock.Elapsed = clock.Duration;
                anyRunning = true;
            }
        }

        return (anyRunning, layoutAffected);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static UiColor LerpColor(UiColor a, UiColor b, float t) => new(
        (byte)Math.Clamp(MathF.Round(Lerp(a.R, b.R, t)), 0, 255),
        (byte)Math.Clamp(MathF.Round(Lerp(a.G, b.G, t)), 0, 255),
        (byte)Math.Clamp(MathF.Round(Lerp(a.B, b.B, t)), 0, 255),
        (byte)Math.Clamp(MathF.Round(Lerp(a.A, b.A, t)), 0, 255));
}
