namespace Driving.Maui.Game;

/// <summary>The first page: the two town games to choose from.</summary>
public sealed class StartPage : ContentPage
{
    public StartPage(Action<TownGame> choose)
    {
        ArgumentNullException.ThrowIfNull(choose);
        BackgroundColor = Color.FromArgb("#1d2a36");
        Button Choice(string name, string what, TownGame game, string colour)
        {
            var button = new Button
            {
                Text = $"{name}\n{what}",
                FontSize = 20,
                LineBreakMode = LineBreakMode.WordWrap,
                BackgroundColor = Color.FromArgb(colour),
                TextColor = Colors.White,
                CornerRadius = 14,
                Padding = new Thickness(24, 16),
                WidthRequest = 420
            };
            button.Clicked += (_, _) => choose(game);
            return button;
        }

        Content = new VerticalStackLayout
        {
            Spacing = 22,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Children =
            {
                new Label { Text = "Mtf Town", FontSize = 44, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#ffd640"), HorizontalOptions = LayoutOptions.Center },
                Choice("Driving", "the Highway Code in a town with its traffic", TownGame.Driving, "#c62828"),
                Choice("Rescue", "fire engine, police car and ambulance on duty", TownGame.Rescue, "#1f4e9c")
            }
        };
        NavigationPage.SetHasNavigationBar(this, false);
    }
}
