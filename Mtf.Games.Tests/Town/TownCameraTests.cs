using Mtf.Games.Interfaces;
using Mtf.Games.Town;

namespace Mtf.Games.Tests.Town;

public sealed class TownCameraTests
{
    [Test]
    public void TheViewIsKeptInTheHostsSettings()
    {
        var host = new Settings();

        TownFollowCamera.Save(host, "Driving.View", TownCamera.Inside);

        Assert.Multiple(() =>
        {
            Assert.That(TownFollowCamera.Load(host, "Driving.View", TownCamera.NorthUp), Is.EqualTo(TownCamera.Inside));
            Assert.That(TownFollowCamera.Load(host, "Rescue.View", TownCamera.Overview), Is.EqualTo(TownCamera.Overview));
            Assert.That(TownFollowCamera.Load(new object(), "Driving.View", TownCamera.HeadingUp), Is.EqualTo(TownCamera.HeadingUp));
        });
    }

    [Test]
    public void AnUnknownKeptViewGivesTheFallback()
    {
        var host = new Settings();
        host.WriteSetting("Driving.View", "Sideways");
        host.WriteSetting("Rescue.View", "17");

        Assert.Multiple(() =>
        {
            Assert.That(TownFollowCamera.Load(host, "Driving.View", TownCamera.NorthUp), Is.EqualTo(TownCamera.NorthUp));
            Assert.That(TownFollowCamera.Load(host, "Rescue.View", TownCamera.NorthUp), Is.EqualTo(TownCamera.NorthUp));
        });
    }

    private sealed class Settings : IGameSettings
    {
        private readonly Dictionary<string, string> values = [];

        public string? ReadSetting(string name) => values.TryGetValue(name, out var value) ? value : null;

        public void WriteSetting(string name, string value) => values[name] = value;
    }
}
