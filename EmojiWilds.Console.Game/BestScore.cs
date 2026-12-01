using System.Globalization;

namespace EmojiWilds.Console.Game;

/// <summary>
/// The best score, kept in the local application data folder of the user.
/// </summary>
internal static class BestScore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Mtf.Games",
        "EmojiWilds.best");

    public static int Load()
    {
        try
        {
            return int.TryParse(File.ReadAllText(FilePath).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var score) ? score : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static void Save(int score)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, score.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The best score is a nicety: the game goes on without it.
        }
    }
}
