using Buccanet.Windows.Core;
using Buccanet.Windows.Rules;
using Xunit;
using static Buccanet.Windows.Tests.Rules.Samples;

namespace Buccanet.Windows.Tests.Rules;

public class VoiceDraftTests
{
    [Fact]
    public void AVoiceDraftShowsInTheRoomListWithItsLength()
    {
        var preview = RoomListPreview.For(Room(Message("1", 1, "")), 11_000);
        Assert.Equal(PreviewKind.VoiceDraft, preview.Kind);
        Assert.Equal("0:11", preview.Body);
        Assert.Equal(PreviewKind.VoiceDraft, RoomListPreview.For(Room(Message("1", 1, ""), draft: "half written"), 4_000).Kind);
        Assert.Equal(PreviewKind.Locked, RoomListPreview.For(Room(Message("1", 1, ""), locked: true), 4_000).Kind);
    }

    [Fact]
    public void AVoiceDraftSurvivesClosingTheAppUntilItIsDeleted()
    {
        var folder = Directory.CreateTempSubdirectory("voice-drafts").FullName;
        try
        {
            var drafts = new VoiceDrafts(folder);
            var changes = 0;
            drafts.Changed += () => changes++;
            drafts.Save(new VoiceDraft("room/with:odd chars", [1, 2, 3], "audio/mp4", 11_000, [9, 8]));
            var reopened = new VoiceDrafts(folder);
            Assert.Equal(11_000UL, reopened.Length("room/with:odd chars"));
            var kept = reopened.Load("room/with:odd chars")!;
            Assert.Equal([1, 2, 3], kept.Audio);
            Assert.Equal([9, 8], kept.Waveform);
            Assert.Equal("audio/mp4", kept.Mime);
            reopened.Delete("room/with:odd chars");
            Assert.Null(new VoiceDrafts(folder).Length("room/with:odd chars"));
            Assert.Null(drafts.Length("other room"));
            Assert.Equal(1, changes);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(VoiceState.Holding)]
    [InlineData(VoiceState.Locked)]
    [InlineData(VoiceState.Paused)]
    public void AnInterruptedRecordingStopsIntoAPreviewKeepingWhatWasRecorded(VoiceState state)
    {
        Assert.Equal(VoiceState.Preview, VoiceStates.OnInterrupted(state));
        Assert.True(VoiceStates.KeepsDraftOnLeaving(state));
    }

    [Fact]
    public void NothingIsKeptWhenNothingWasRecorded()
    {
        Assert.Equal(VoiceState.Idle, VoiceStates.OnInterrupted(VoiceState.Idle));
        Assert.Equal(VoiceState.Preview, VoiceStates.OnInterrupted(VoiceState.Preview));
        Assert.False(VoiceStates.KeepsDraftOnLeaving(VoiceState.Idle));
        Assert.True(VoiceStates.KeepsDraftOnLeaving(VoiceState.Preview));
    }
}
