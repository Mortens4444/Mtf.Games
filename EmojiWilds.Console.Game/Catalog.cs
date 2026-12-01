namespace EmojiWilds.Console.Game;

internal enum ItemKind
{
    Food,
    Pepper,
    Cake,
    Drink,
    Mushroom,
    PoisonMushroom,
    Clover,
    Knife,
    Hammer,
    Bow,
    Fire,
    Wrench,
    Flashlight,
    Key,
    Gift,
    Balloon,
    Backpack,
    Phoenix
}

/// <summary>
/// A kind of thing that lies on the ground. Food counts for the goal of the level.
/// </summary>
internal sealed record ItemType(ItemKind Kind, string Glyph, string Name, int Points, int Energy)
{
    public bool IsFood => Kind is ItemKind.Food or ItemKind.Pepper or ItemKind.Cake;
}

internal static class Items
{
    public static readonly ItemType Pepper = new(ItemKind.Pepper, Glyphs.HotPepper, "hot pepper", 15, 10);
    public static readonly ItemType Cake = new(ItemKind.Cake, Glyphs.Cake, "birthday cake", 50, Game.MaxEnergy);
    public static readonly ItemType Mushroom = new(ItemKind.Mushroom, Glyphs.Mushroom, "red mushroom", 20, 5);
    public static readonly ItemType PoisonMushroom = new(ItemKind.PoisonMushroom, Glyphs.BrownMushroom, "brown mushroom", 0, 5);
    public static readonly ItemType Clover = new(ItemKind.Clover, Glyphs.Clover, "four leaf clover", 10, 0);
    public static readonly ItemType Knife = new(ItemKind.Knife, Glyphs.Knife, "knife", 10, 0);
    public static readonly ItemType Hammer = new(ItemKind.Hammer, Glyphs.Hammer, "hammer", 10, 0);
    public static readonly ItemType Bow = new(ItemKind.Bow, Glyphs.Bow, "bow", 10, 0);
    public static readonly ItemType Fire = new(ItemKind.Fire, Glyphs.Fire, "fire", 10, 0);
    public static readonly ItemType Wrench = new(ItemKind.Wrench, Glyphs.Wrench, "wrench", 10, 0);
    public static readonly ItemType Flashlight = new(ItemKind.Flashlight, Glyphs.Flashlight, "flashlight", 10, 0);
    public static readonly ItemType Key = new(ItemKind.Key, Glyphs.Key, "key", 10, 0);
    public static readonly ItemType Gift = new(ItemKind.Gift, Glyphs.Gift, "gift", 0, 0);
    public static readonly ItemType Balloon = new(ItemKind.Balloon, Glyphs.Balloon, "balloon", 10, 0);
    public static readonly ItemType Backpack = new(ItemKind.Backpack, Glyphs.Backpack, "backpack", 10, 0);
    public static readonly ItemType Phoenix = new(ItemKind.Phoenix, Glyphs.Phoenix, "phoenix", 100, 0);

    public static readonly ItemType Wine = Drink(Glyphs.Wine, "glass of wine");
    public static readonly ItemType Cocktail = Drink(Glyphs.Cocktail, "cocktail");
    public static readonly ItemType TropicalDrink = Drink(Glyphs.TropicalDrink, "tropical drink");
    public static readonly ItemType Beer = Drink(Glyphs.Beer, "beer");

    public static readonly ItemType Tomato = Fruit(Glyphs.Tomato, "tomato");
    public static readonly ItemType Eggplant = Fruit(Glyphs.Eggplant, "eggplant");
    public static readonly ItemType Corn = Fruit(Glyphs.Corn, "corn");
    public static readonly ItemType Grapes = Fruit(Glyphs.Grapes, "bunch of grapes");
    public static readonly ItemType Melon = Fruit(Glyphs.Melon, "melon");
    public static readonly ItemType Watermelon = Fruit(Glyphs.Watermelon, "watermelon");
    public static readonly ItemType Tangerine = Fruit(Glyphs.Tangerine, "tangerine");
    public static readonly ItemType Lemon = Fruit(Glyphs.Lemon, "lemon");
    public static readonly ItemType Lime = Fruit(Glyphs.Lime, "lime");
    public static readonly ItemType Banana = Fruit(Glyphs.Banana, "banana");
    public static readonly ItemType Pineapple = Fruit(Glyphs.Pineapple, "pineapple");
    public static readonly ItemType RedApple = Fruit(Glyphs.RedApple, "red apple");
    public static readonly ItemType GreenApple = Fruit(Glyphs.GreenApple, "green apple");
    public static readonly ItemType Pear = Fruit(Glyphs.Pear, "pear");
    public static readonly ItemType Peach = Fruit(Glyphs.Peach, "peach");
    public static readonly ItemType Cherries = Fruit(Glyphs.Cherries, "pair of cherries");
    public static readonly ItemType Strawberry = Fruit(Glyphs.Strawberry, "strawberry");
    public static readonly ItemType SweetPotato = Fruit(Glyphs.SweetPotato, "sweet potato");

    public static readonly ItemType HotDog = Meal(Glyphs.HotDog, "hot dog");
    public static readonly ItemType Hamburger = Meal(Glyphs.Hamburger, "hamburger");
    public static readonly ItemType Pizza = Meal(Glyphs.Pizza, "slice of pizza");
    public static readonly ItemType Meat = Meal(Glyphs.Meat, "piece of meat");
    public static readonly ItemType Poultry = Meal(Glyphs.Poultry, "drumstick");
    public static readonly ItemType RiceCracker = Meal(Glyphs.RiceCracker, "rice cracker");
    public static readonly ItemType RiceBall = Meal(Glyphs.RiceBall, "rice ball");
    public static readonly ItemType Rice = Meal(Glyphs.Rice, "bowl of rice");
    public static readonly ItemType Curry = Meal(Glyphs.Curry, "curry");
    public static readonly ItemType Spaghetti = Meal(Glyphs.Spaghetti, "spaghetti");
    public static readonly ItemType Bread = Meal(Glyphs.Bread, "loaf of bread");
    public static readonly ItemType Fries = Meal(Glyphs.Fries, "portion of fries");
    public static readonly ItemType Sushi = Meal(Glyphs.Sushi, "sushi");

    public static readonly ItemType ShavedIce = Sweet(Glyphs.ShavedIce, "shaved ice");
    public static readonly ItemType IceCream = Sweet(Glyphs.IceCream, "ice cream");
    public static readonly ItemType Doughnut = Sweet(Glyphs.Doughnut, "doughnut");
    public static readonly ItemType Cookie = Sweet(Glyphs.Cookie, "cookie");
    public static readonly ItemType Chocolate = Sweet(Glyphs.Chocolate, "chocolate bar");
    public static readonly ItemType Candy = Sweet(Glyphs.Candy, "candy");
    public static readonly ItemType Lollipop = Sweet(Glyphs.Lollipop, "lollipop");
    public static readonly ItemType Custard = Sweet(Glyphs.Custard, "custard");
    public static readonly ItemType Honey = Sweet(Glyphs.Honey, "pot of honey");
    public static readonly ItemType Shortcake = Sweet(Glyphs.Shortcake, "shortcake");
    public static readonly ItemType Popcorn = Sweet(Glyphs.Popcorn, "popcorn");

    private static ItemType Fruit(string glyph, string name) => new(ItemKind.Food, glyph, name, 10, 15);

    private static ItemType Meal(string glyph, string name) => new(ItemKind.Food, glyph, name, 20, 30);

    private static ItemType Sweet(string glyph, string name) => new(ItemKind.Food, glyph, name, 15, 10);

    private static ItemType Drink(string glyph, string name) => new(ItemKind.Drink, glyph, name, 5, 5);
}

internal enum Behavior
{
    /// <summary>Walks around and does no harm.</summary>
    Grazer,

    /// <summary>Swims around in the water and does no harm.</summary>
    Swimmer,

    /// <summary>Chases the player as soon as it notices it.</summary>
    Hunter,

    /// <summary>A fast hunter that flutters around on its way.</summary>
    Swarm,

    /// <summary>The guard of the portal on the boss levels. It breathes fire.</summary>
    Boss
}

internal sealed record AnimalType(
    string Glyph,
    string Name,
    Behavior Behavior,
    int Hp,
    int MoveEvery,
    int Sight,
    int Points,
    string Attack = "bites",
    bool Amphibious = false)
{
    public bool IsHostile => Behavior is Behavior.Hunter or Behavior.Swarm or Behavior.Boss;
}

internal static class Animals
{
    public static readonly AnimalType Sheep = Grazer(Glyphs.Sheep, "sheep", 5);
    public static readonly AnimalType Cow = Grazer(Glyphs.Cow, "cow", 6);
    public static readonly AnimalType Pig = Grazer(Glyphs.Pig, "pig", 5);
    public static readonly AnimalType Rooster = Grazer(Glyphs.Rooster, "rooster", 3);
    public static readonly AnimalType Horse = Grazer(Glyphs.Horse, "horse", 3);
    public static readonly AnimalType Donkey = Grazer(Glyphs.Donkey, "donkey", 5);
    public static readonly AnimalType Snail = Grazer(Glyphs.Snail, "snail", 10);
    public static readonly AnimalType LadyBeetle = Grazer(Glyphs.LadyBeetle, "lady beetle", 3);
    public static readonly AnimalType Rabbit = Grazer(Glyphs.Rabbit, "rabbit", 2);
    public static readonly AnimalType Camel = Grazer(Glyphs.Camel, "camel", 6);
    public static readonly AnimalType Goat = Grazer(Glyphs.Goat, "goat", 4);
    public static readonly AnimalType Ram = Grazer(Glyphs.Ram, "ram", 4);
    public static readonly AnimalType WaterBuffalo = Grazer(Glyphs.WaterBuffalo, "water buffalo", 6);
    public static readonly AnimalType Ox = Grazer(Glyphs.Ox, "ox", 6);
    public static readonly AnimalType Dog = Grazer(Glyphs.Dog, "dog", 3);
    public static readonly AnimalType Poodle = Grazer(Glyphs.Poodle, "poodle", 3);
    public static readonly AnimalType Cat = Grazer(Glyphs.Cat, "cat", 3);
    public static readonly AnimalType Mouse = Grazer(Glyphs.Mouse, "mouse", 2);
    public static readonly AnimalType Turtle = Grazer(Glyphs.Turtle, "turtle", 8);
    public static readonly AnimalType Penguin = Grazer(Glyphs.Penguin, "penguin", 4);
    public static readonly AnimalType Elephant = Grazer(Glyphs.Elephant, "elephant", 6);
    public static readonly AnimalType Monkey = Grazer(Glyphs.Monkey, "monkey", 2);

    public static readonly AnimalType Fish = new(Glyphs.Fish, "fish", Behavior.Swimmer, 1, 3, 0, 0);
    public static readonly AnimalType Whale = new(Glyphs.Whale, "whale", Behavior.Swimmer, 1, 6, 0, 0);

    public static readonly AnimalType Snake = new(Glyphs.Snake, "snake", Behavior.Hunter, 1, 4, 6, 30);
    public static readonly AnimalType Leopard = new(Glyphs.Leopard, "leopard", Behavior.Hunter, 2, 3, 8, 50, "pounces");
    public static readonly AnimalType Tiger = new(Glyphs.Tiger, "tiger", Behavior.Hunter, 3, 3, 8, 70, "pounces");
    public static readonly AnimalType Crocodile = new(Glyphs.Crocodile, "crocodile", Behavior.Hunter, 2, 4, 5, 50, "snaps", Amphibious: true);
    public static readonly AnimalType Bee = new(Glyphs.Bee, "bee", Behavior.Swarm, 1, 2, 7, 15, "stings");
    public static readonly AnimalType Ant = new(Glyphs.Ant, "ant", Behavior.Swarm, 1, 3, 6, 10);
    public static readonly AnimalType Rat = new(Glyphs.Rat, "rat", Behavior.Swarm, 1, 2, 7, 15, "nibbles");
    public static readonly AnimalType Dragon = new(Glyphs.Dragon, "dragon", Behavior.Boss, 10, 3, 99, 500, "claws");

    private static AnimalType Grazer(string glyph, string name, int moveEvery) => new(glyph, name, Behavior.Grazer, 1, moveEvery, 0, 0);
}

internal enum Perk
{
    Hoarder,
    Shell,
    Swimmer,
    Shadow,
    Archer
}

internal sealed record Hero(string Glyph, string Name, int Hearts, Perk Perk, string Description);

internal static class Heroes
{
    public static readonly Hero[] All =
    [
        new(Glyphs.Squirrel, "Squirrel", 4, Perk.Hoarder, "Hoarder: food gives half again as many points and energy."),
        new(Glyphs.Turtle, "Turtle", 6, Perk.Shell, "Shell: six hearts instead of four."),
        new(Glyphs.Penguin, "Penguin", 4, Perk.Swimmer, "Swimmer: swims through the water."),
        new(Glyphs.BlackCat, "Black cat", 4, Perk.Shadow, "Shadow: hunters notice it only from close by."),
        new(Glyphs.Rabbit, "Rabbit", 4, Perk.Archer, "Archer: starts with a bow and eight arrows.")
    ];
}

internal enum HazardKind
{
    Storm,
    Tornado,
    Volcano
}

/// <summary>
/// The look and the inhabitants of a level. The levels go through the themes, and every round is harder than the previous one.
/// </summary>
internal sealed class Theme
{
    public required string Name { get; init; }

    public required string Icon { get; init; }

    public required int Ground { get; init; }

    public required int Water { get; init; }

    public bool Night { get; init; }

    public required string[] Buildings { get; init; }

    public required string[] Plants { get; init; }

    public int TallGrassPatches { get; init; }

    public int Ruins { get; init; }

    public int Ponds { get; init; }

    public int PondSize { get; init; }

    public required AnimalType[] Grazers { get; init; }

    public required AnimalType[] Hunters { get; init; }

    public AnimalType[] Swimmers { get; init; } = [];

    public AnimalType? Boss { get; init; }

    public required ItemType[] Foods { get; init; }

    public ItemType[] Treats { get; init; } = [];

    public HazardKind[] Hazards { get; init; } = [];
}

internal static class Themes
{
    public static readonly Theme Meadow = new()
    {
        Name = "Meadow",
        Icon = Glyphs.Park,
        Ground = 0x3E7B32,
        Water = 0x2B5FA8,
        Buildings = [Glyphs.House, Glyphs.HouseWithGarden],
        Plants = [Glyphs.Tulip, Glyphs.Rose, Glyphs.Herb],
        TallGrassPatches = 4,
        Ruins = 3,
        Ponds = 2,
        PondSize = 14,
        Grazers = [Animals.Sheep, Animals.Cow, Animals.Pig, Animals.Rooster, Animals.Horse, Animals.Donkey, Animals.Snail, Animals.LadyBeetle, Animals.Rabbit],
        Hunters = [Animals.Snake, Animals.Bee],
        Swimmers = [Animals.Fish],
        Foods = [Items.RedApple, Items.GreenApple, Items.Pear, Items.Peach, Items.Cherries, Items.Strawberry, Items.Grapes, Items.Tomato, Items.Corn, Items.Eggplant, Items.Tangerine],
        Treats = [Items.Clover, Items.Mushroom, Items.PoisonMushroom],
        Hazards = [HazardKind.Storm]
    };

    public static readonly Theme Desert = new()
    {
        Name = "Desert",
        Icon = Glyphs.Desert,
        Ground = 0xB8914C,
        Water = 0x2E86B8,
        Buildings = [Glyphs.Mosque, Glyphs.Kaaba, Glyphs.Temple, Glyphs.Desert],
        Plants = [Glyphs.Herb],
        TallGrassPatches = 1,
        Ruins = 3,
        Ponds = 1,
        PondSize = 10,
        Grazers = [Animals.Camel, Animals.Donkey, Animals.Goat],
        Hunters = [Animals.Snake, Animals.Leopard, Animals.Ant],
        Swimmers = [Animals.Fish],
        Foods = [Items.Watermelon, Items.Melon, Items.Lemon, Items.Lime, Items.HotDog, Items.Bread, Items.SweetPotato, Items.Honey],
        Treats = [Items.Pepper, Items.Mushroom, Items.PoisonMushroom],
        Hazards = [HazardKind.Tornado]
    };

    public static readonly Theme City = new()
    {
        Name = "City",
        Icon = Glyphs.Office,
        Ground = 0x5B5E66,
        Water = 0x2D4D78,
        Night = true,
        Buildings =
        [
            Glyphs.Office, Glyphs.DepartmentStore, Glyphs.Shop, Glyphs.Bank, Glyphs.Hospital, Glyphs.PostOffice,
            Glyphs.Hotel, Glyphs.HeartHotel, Glyphs.School, Glyphs.Factory, Glyphs.Stadium
        ],
        Plants = [Glyphs.Tulip, Glyphs.Rose],
        TallGrassPatches = 1,
        Ruins = 2,
        Ponds = 1,
        PondSize = 12,
        Grazers = [Animals.Dog, Animals.Poodle, Animals.Cat, Animals.Mouse],
        Hunters = [Animals.Rat, Animals.Crocodile],
        Swimmers = [Animals.Fish],
        Foods =
        [
            Items.Hamburger, Items.Pizza, Items.Fries, Items.HotDog, Items.Doughnut, Items.Cookie, Items.IceCream,
            Items.ShavedIce, Items.Chocolate, Items.Candy, Items.Lollipop, Items.Custard, Items.Popcorn, Items.Shortcake
        ],
        Treats = [Items.Wine, Items.Cocktail, Items.TropicalDrink, Items.Beer, Items.Pepper],
        Hazards = [HazardKind.Storm]
    };

    public static readonly Theme Island = new()
    {
        Name = "Island",
        Icon = Glyphs.Island,
        Ground = 0x2F7F45,
        Water = 0x1E70B5,
        Buildings = [Glyphs.Island],
        Plants = [Glyphs.Herb, Glyphs.Tulip],
        TallGrassPatches = 4,
        Ruins = 2,
        Ponds = 5,
        PondSize = 22,
        Grazers = [Animals.Turtle, Animals.Penguin, Animals.Elephant, Animals.Monkey],
        Hunters = [Animals.Tiger, Animals.Crocodile],
        Swimmers = [Animals.Whale, Animals.Fish],
        Foods =
        [
            Items.Banana, Items.Pineapple, Items.Watermelon, Items.Melon, Items.Peach, Items.Sushi, Items.RiceBall,
            Items.RiceCracker, Items.Rice, Items.Curry, Items.SweetPotato
        ],
        Treats = [Items.Mushroom, Items.PoisonMushroom, Items.Clover],
        Hazards = [HazardKind.Volcano]
    };

    public static readonly Theme Mountains = new()
    {
        Name = "Mountains",
        Icon = Glyphs.Mountain,
        Ground = 0x666B73,
        Water = 0x35648F,
        Night = true,
        Buildings = [Glyphs.Mountain, Glyphs.Castle, Glyphs.Temple],
        Plants = [Glyphs.Herb],
        TallGrassPatches = 2,
        Ruins = 3,
        Ponds = 1,
        PondSize = 10,
        Grazers = [Animals.Goat, Animals.Ram, Animals.WaterBuffalo, Animals.Ox],
        Hunters = [Animals.Tiger, Animals.Leopard],
        Swimmers = [Animals.Fish],
        Boss = Animals.Dragon,
        Foods = [Items.Meat, Items.Poultry, Items.Spaghetti, Items.Bread, Items.Shortcake, Items.Cookie, Items.Honey, Items.Corn],
        Treats = [Items.Pepper, Items.Mushroom, Items.Clover],
        Hazards = [HazardKind.Storm, HazardKind.Volcano, HazardKind.Tornado]
    };

    public static readonly Theme[] All = [Meadow, Desert, City, Island, Mountains];

    public static Theme ForLevel(int number) => All[(number - 1) % All.Length];

    /// <summary>
    /// The round of the level: 0 for the first five levels, 1 for the next five, and so on.
    /// </summary>
    public static int RoundOf(int number) => (number - 1) / All.Length;
}
