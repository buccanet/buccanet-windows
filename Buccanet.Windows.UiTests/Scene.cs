using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Buccanet.Windows.UiTests;

/// <summary>Where each scenario starts: a fresh profile, the group with a first message, and Grace let in.</summary>
public sealed class Scene : IDisposable
{
    private Scene(AppRun app, SecondDevice grace, string roomId, string data)
    {
        App = app;
        Grace = grace;
        RoomId = roomId;
        Data = data;
    }

    public AppRun App { get; }
    public SecondDevice Grace { get; }
    public string RoomId { get; }
    public string Data { get; }

    /// <param name="environment">More choices for the app, as a sound file to record from; the folder of the app's data is passed in.</param>
    public static async Task<Scene> StartAsync(string prefix, Func<string, IReadOnlyDictionary<string, string>>? environment = null)
    {
        var data = Path.Combine(Path.GetTempPath(), "buccanet-ui-" + Guid.NewGuid());
        Directory.CreateDirectory(data);
        var app = AppRun.Start(data, "Light", "en-US", environment?.Invoke(data));
        app.Prefix = prefix;
        Steps.Onboard(app);
        Steps.CreateGroup(app);
        Steps.SendFirstMessage(app);
        var (grace, roomId) = await Steps.BringInGraceAsync(app);
        return new Scene(app, grace, roomId, data);
    }

    public void Dispose() => App.Dispose();
}
