using Deckle.Audio.Internal;
using Xunit;

namespace Deckle.Audio.Tests;

[Trait("Category", "system")]
public sealed class PortAudioCaptureSystemTests
{
    private static void RequireOptIn() => Assert.SkipUnless(
        string.Equals(Environment.GetEnvironmentVariable("DECKLE_AUDIO_RUN_SYSTEM"), "1", StringComparison.Ordinal),
        "Set DECKLE_AUDIO_RUN_SYSTEM=1 to run the PortAudio system tests.");

    [Fact]
    public void TheMicrophoneListHoldsCaptureEndpointsOnly()
    {
        RequireOptIn();

        IReadOnlyList<PortAudioInputDevice> inputs = PortAudioHost.Invoke(PortAudioHost.ListInputs);

        Assert.All(inputs, input => Assert.StartsWith("{0.0.1.", input.EndpointId, StringComparison.Ordinal));
        Assert.True(inputs.Count(input => input.IsDefault) <= 1);
    }

    [Fact]
    public void AnUnknownMicrophoneIsReportedAsNotDetected()
    {
        RequireOptIn();

        ProbeResult probe = new MicrophoneCapture().Probe("{0.0.1.00000000}.{00000000-0000-0000-0000-000000000000}");

        Assert.False(probe.Ok);
        Assert.Equal(MicErrorKind.NotDetected, probe.Kind);
    }

    [Fact]
    public void ATakeOnTheDefaultMicrophoneReturnsSixteenKilohertzAudio()
    {
        RequireOptIn();
        bool hasMicrophone = PortAudioHost.Invoke(() => PortAudioHost.ListInputs().Any(input => input.IsDefault));
        Assert.SkipUnless(hasMicrophone, "This machine has no default microphone.");

        var capture = new MicrophoneCapture();
        CaptureSource? source = null;
        int frames = 0;
        capture.Opened += s => source = s;
        capture.Frame += _ => frames++;

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1.5));
        CaptureResult result = capture.Record(new Host(), stop.Token);

        Assert.Equal(CaptureOutcome.Completed, result.Outcome);
        Assert.NotNull(source);
        Assert.InRange(result.Pcm.Length, 16_000, 32_000);
        Assert.Equal(result.Pcm.Length / 800, frames);
    }

    private sealed class Host : IAudioRecordingHost
    {
        public string AudioInputEndpointId => "";
        public int MaxRecordingDurationSeconds => 0;
        public double VoiceLevelDbfs => -45.0;
        public string RecordingPurpose => "system_test";
    }
}
