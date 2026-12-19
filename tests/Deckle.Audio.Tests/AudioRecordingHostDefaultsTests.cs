using Xunit;

namespace Deckle.Audio.Tests;

public sealed class AudioRecordingHostDefaultsTests
{
    [Fact]
    [Trait("Category", "unit")]
    public void AHostThatDeclaresOnlyTheOriginalMembersIsADictationThatKeepsItsAudio()
    {
        IAudioRecordingHost host = new OriginalMembersHost();

        Assert.Equal("dictation", host.RecordingPurpose);
        Assert.True(host.RetainsAudio);
    }

    private sealed class OriginalMembersHost : IAudioRecordingHost
    {
        public string AudioInputEndpointId => "";
        public int MaxRecordingDurationSeconds => 0;
        public double VoiceLevelDbfs => new CaptureSettings().VoiceLevelDbfs;
    }
}
