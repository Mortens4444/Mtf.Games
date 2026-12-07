namespace EmojiWilds.WinForms.Game;

internal static class Program
{
    /// <summary>
    /// Starts the game in a window. "--seed 42" plays the same maps again.
    /// </summary>
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var form = new EmojiWildsForm(new App(App.RandomFrom(args)));
        Application.Run(form);
    }
}
