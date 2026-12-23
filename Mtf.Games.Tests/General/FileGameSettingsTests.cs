using Mtf.Games.General;

namespace Mtf.Games.Tests.General;

public sealed class FileGameSettingsTests
{
    private string folder = string.Empty;

    [SetUp]
    public void CreateFolder()
    {
        folder = Path.Combine(Path.GetTempPath(), "Mtf.Games.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
    }

    [TearDown]
    public void RemoveFolder() => Directory.Delete(folder, true);

    [Test]
    public void ASettingOutlivesItsReader()
    {
        var path = Path.Combine(folder, "deep", "settings.json");
        new FileGameSettings(path).WriteSetting("Driving.View", "Inside");

        Assert.Multiple(() =>
        {
            Assert.That(new FileGameSettings(path).ReadSetting("Driving.View"), Is.EqualTo("Inside"));
            Assert.That(new FileGameSettings(path).ReadSetting("Rescue.View"), Is.Null);
        });
    }

    [Test]
    public void ABrokenFileIsNoError()
    {
        var path = Path.Combine(folder, "settings.json");
        File.WriteAllText(path, "{ not json");
        var settings = new FileGameSettings(path);

        Assert.That(settings.ReadSetting("Driving.View"), Is.Null);
        settings.WriteSetting("Driving.View", "Overview");
        Assert.That(new FileGameSettings(path).ReadSetting("Driving.View"), Is.EqualTo("Overview"));
    }
}
