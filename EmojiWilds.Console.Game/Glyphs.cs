namespace EmojiWilds.Console.Game;

/// <summary>
/// The pictures of the game. A character that is drawn as text by default gets the variation selector 16 (U+FE0F),
/// so the terminal draws it as a two column wide emoji. The sequences joined by a zero width joiner (U+200D) are written
/// with escapes, because the joiner is invisible in the source.
/// </summary>
internal static class Glyphs
{
    public const string Empty = "  ";

    // Animals
    public const string Squirrel = "\U0001F43F️";
    public const string Camel = "🐪";
    public const string Donkey = "🫏";
    public const string Poodle = "🐩";
    public const string Penguin = "🐧";
    public const string Phoenix = "\U0001F426‍\U0001F525";
    public const string Turtle = "🐢";
    public const string Fish = "🐟";
    public const string LadyBeetle = "🐞";
    public const string Bee = "🐝";
    public const string Ant = "🐜";
    public const string Elephant = "🐘";
    public const string Pig = "🐖";
    public const string Dog = "🐕";
    public const string Rooster = "🐓";
    public const string Monkey = "🐒";
    public const string Sheep = "🐑";
    public const string Goat = "🐐";
    public const string Ram = "🐏";
    public const string Horse = "🐎";
    public const string Snake = "🐍";
    public const string Snail = "🐌";
    public const string Whale = "🐋";
    public const string Crocodile = "🐊";
    public const string Dragon = "🐉";
    public const string BlackCat = "\U0001F408‍⬛";
    public const string Cat = "🐈";
    public const string Rabbit = "🐇";
    public const string Leopard = "🐆";
    public const string Tiger = "🐅";
    public const string Cow = "🐄";
    public const string WaterBuffalo = "🐃";
    public const string Ox = "🐂";
    public const string Mouse = "🐁";
    public const string Rat = "🐀";

    // Weather
    public const string Tornado = "\U0001F32A️";
    public const string Storm = "\U0001F329️";
    public const string Volcano = "🌋";
    public const string Portal = "🌀";

    // Buildings and places
    public const string Mosque = "🕌";
    public const string Kaaba = "🕋";
    public const string Castle = "🏯";
    public const string Factory = "🏭";
    public const string School = "🏫";
    public const string DepartmentStore = "🏬";
    public const string Shop = "🏪";
    public const string HeartHotel = "🏩";
    public const string Hotel = "🏨";
    public const string Bank = "🏦";
    public const string Hospital = "🏥";
    public const string PostOffice = "🏤";
    public const string Office = "🏢";
    public const string HouseWithGarden = "🏡";
    public const string House = "🏠";
    public const string Stadium = "\U0001F3DF️";
    public const string Park = "\U0001F3DE️";
    public const string Island = "\U0001F3DD️";
    public const string Desert = "\U0001F3DC️";
    public const string Temple = "\U0001F3DB️";
    public const string Ruin = "\U0001F3DA️";
    public const string Mountain = "\U0001F3D4️";

    // Tools and treasures
    public const string Knife = "🔪";
    public const string Bow = "🏹";
    public const string Hammer = "🔨";
    public const string Wrench = "🔧";
    public const string Fire = "🔥";
    public const string Flashlight = "🔦";
    public const string Key = "🔑";
    public const string Locked = "🔒";
    public const string Unlocked = "🔓";
    public const string Gift = "🎁";
    public const string Cake = "🎂";
    public const string Balloon = "🎈";
    public const string Backpack = "🎒";

    // Plants and food
    public const string HotDog = "🌭";
    public const string HotPepper = "\U0001F336️";
    public const string Tulip = "🌷";
    public const string Rose = "🌹";
    public const string RiceEar = "🌾";
    public const string Corn = "🌽";
    public const string Clover = "🍀";
    public const string Herb = "🌿";
    public const string Mushroom = "🍄";
    public const string BrownMushroom = "\U0001F344‍\U0001F7EB";
    public const string Tomato = "🍅";
    public const string Eggplant = "🍆";
    public const string Grapes = "🍇";
    public const string Melon = "🍈";
    public const string Watermelon = "🍉";
    public const string Tangerine = "🍊";
    public const string Lemon = "🍋";
    public const string Lime = "\U0001F34B‍\U0001F7E9";
    public const string Banana = "🍌";
    public const string Pineapple = "🍍";
    public const string RedApple = "🍎";
    public const string GreenApple = "🍏";
    public const string Pear = "🍐";
    public const string Peach = "🍑";
    public const string Cherries = "🍒";
    public const string Strawberry = "🍓";
    public const string Hamburger = "🍔";
    public const string Pizza = "🍕";
    public const string Meat = "🍖";
    public const string Poultry = "🍗";
    public const string RiceCracker = "🍘";
    public const string RiceBall = "🍙";
    public const string Rice = "🍚";
    public const string Curry = "🍛";
    public const string Spaghetti = "🍝";
    public const string Bread = "🍞";
    public const string Fries = "🍟";
    public const string SweetPotato = "🍠";
    public const string Sushi = "🍣";
    public const string ShavedIce = "🍧";
    public const string IceCream = "🍦";
    public const string Doughnut = "🍩";
    public const string Cookie = "🍪";
    public const string Chocolate = "🍫";
    public const string Candy = "🍬";
    public const string Lollipop = "🍭";
    public const string Custard = "🍮";
    public const string Honey = "🍯";
    public const string Shortcake = "🍰";
    public const string Wine = "🍷";
    public const string Cocktail = "🍸";
    public const string TropicalDrink = "🍹";
    public const string Beer = "🍺";
    public const string Popcorn = "🍿";

    // Status line
    public const string Heart = "💖";
    public const string EmptyHeart = "🖤";
    public const string Energy = "⚡";
    public const string Trophy = "🏆";
    public const string Dizzy = "💫";
    public const string Sparkles = "✨";
}
