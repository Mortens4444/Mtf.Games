namespace Driving.Maui.Game;

/// <summary>One window: the choice of the games, then the page of the one chosen; its Exit leads back to the choice.</summary>
public sealed class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window { Title = "Mtf Town", Width = 1200, Height = 900 };
        GamePage? playing = null;
        StartPage? start = null;
        start = new StartPage(game =>
        {
            playing = new GamePage(game, () =>
            {
                playing = null;
                window.Page = start;
            });
            window.Page = playing;
        });
        window.Page = start;
        window.Destroying += (_, _) => playing?.Stop();
        return window;
    }
}
