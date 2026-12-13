using Buccanet.Windows.Core;
using Xunit;

namespace Buccanet.Windows.Tests.Rules;

public class LastPlaceTests
{
    [Fact]
    public void ThePlaceSurvivesARestartUntilNoRoomIsOpen()
    {
        var folder = Directory.CreateTempSubdirectory("last-place").FullName;
        try
        {
            Assert.Null(LastPlace.Load(folder));
            LastPlace.Save(folder, new LastPlace("room-1", "message-9"));
            Assert.Equal(new LastPlace("room-1", "message-9"), LastPlace.Load(folder));
            LastPlace.Save(folder, new LastPlace("room-2", null));
            Assert.Equal(new LastPlace("room-2", null), LastPlace.Load(folder));
            LastPlace.Save(folder, null);
            Assert.Null(LastPlace.Load(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
