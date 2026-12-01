using System.Diagnostics.CodeAnalysis;

namespace EmojiWilds.Console.Game;

internal enum GameCommand
{
    None,
    Up,
    Down,
    Left,
    Right,
    Shoot,
    Fire
}

internal enum Weapon
{
    None,
    Knife,
    Hammer
}

/// <summary>
/// The state and the rules of a running game. One call of <see cref="Update"/> is one game moment, a tenth of a second.
/// The game knows nothing about the terminal, so the tests can play it.
/// </summary>
internal sealed class Game
{
    public const int TicksPerSecond = 10;
    public const int MaxEnergy = 100;
    private const int MessageTicks = 45;
    private const int FoodOnMap = 6;
    private const int BonusOnMap = 3;
    private const int EnergyDrainTicks = 6;
    private const int StarvingTicks = 30;
    private const int HurtTicks = 15;
    private const int DizzyTicks = 50;
    private const int RampageTicks = 60;
    private const int FloatTicks = 90;
    private readonly Random random;

    public Game(Hero hero, int width, int height, Random random)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(random);

        Hero = hero;
        this.random = random;
        MaxHearts = hero.Hearts;
        Hearts = hero.Hearts;
        Energy = MaxEnergy;
        if (hero.Perk == Perk.Archer)
        {
            Arrows = 8;
        }

        StartLevel(1, width, height);
    }

    public Hero Hero { get; }

    public Level Level { get; private set; }

    public Position Player { get; set; }

    public Direction Facing { get; private set; } = Direction.Right;

    public int Hearts { get; set; }

    public int MaxHearts { get; }

    public int Energy { get; set; }

    public int Score { get; private set; }

    public int Arrows { get; set; }

    public int FireCharges { get; set; }

    public int Keys { get; set; }

    public int ExtraLives { get; set; }

    public Weapon Weapon { get; set; }

    public bool HasFlashlight { get; set; }

    public bool HasBackpack { get; set; }

    public int FoodEaten { get; set; }

    /// <summary>
    /// The moments the player cannot be hurt after a hit.
    /// </summary>
    public int Invulnerable { get; set; }

    /// <summary>
    /// The moments the controls are still reversed after a drink.
    /// </summary>
    public int Dizzy { get; set; }

    /// <summary>
    /// The moments of the red mushroom: hunters flee and fall at a touch.
    /// </summary>
    public int Rampage { get; set; }

    /// <summary>
    /// The moments the balloon still carries the player over the water.
    /// </summary>
    public int Float { get; set; }

    /// <summary>
    /// The game moments since the start of the level.
    /// </summary>
    public int Tick { get; private set; }

    public bool IsOver { get; private set; }

    public bool LevelComplete { get; private set; }

    /// <summary>
    /// The points for the last completed level.
    /// </summary>
    public int LevelBonus { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public int MessageTimer { get; private set; }

    public int ArrowCapacity => HasBackpack ? 16 : 8;

    public int FireCapacity => HasBackpack ? 8 : 4;

    public bool CanSwim => Hero.Perk == Perk.Swimmer || Float > 0;

    public bool IsHidden => Level[Player].Kind == TileKind.TallGrass;

    public Animal? Boss => Level.Animals.Find(animal => animal.Type.Behavior == Behavior.Boss && !animal.IsDead);

    public bool PortalIsOpen => FoodEaten >= Level.FoodGoal && Boss == null;

    private int Round => Themes.RoundOf(Level.Number);

    public void NextLevel(int width, int height) => StartLevel(Level.Number + 1, width, height);

    public void Update(GameCommand command)
    {
        if (IsOver || LevelComplete)
        {
            return;
        }

        Tick++;
        switch (command)
        {
            case GameCommand.Up:
                MovePlayer(Direction.Up);
                break;
            case GameCommand.Down:
                MovePlayer(Direction.Down);
                break;
            case GameCommand.Left:
                MovePlayer(Direction.Left);
                break;
            case GameCommand.Right:
                MovePlayer(Direction.Right);
                break;
            case GameCommand.Shoot:
                Shoot();
                break;
            case GameCommand.Fire:
                BreatheFire();
                break;
        }

        if (!LevelComplete)
        {
            UpdateProjectiles();
            UpdateAnimals();
            UpdateHazards();
            UpdateStatus();
        }

        Level.Animals.RemoveAll(animal => animal.IsDead);
        if (MessageTimer > 0)
        {
            MessageTimer--;
        }
    }

    public void Say(string message)
    {
        Message = message;
        MessageTimer = MessageTicks;
    }

    [MemberNotNull(nameof(Level))]
    private void StartLevel(int number, int width, int height)
    {
        Level = LevelGenerator.Generate(width, height, number, random);
        Player = Level.Start;
        Facing = Direction.Right;
        FoodEaten = 0;
        Keys = 0;
        Dizzy = 0;
        Float = 0;
        Rampage = 0;
        Invulnerable = 20;
        Tick = 0;
        Energy = Math.Max(Energy, 60);
        LevelComplete = false;
        LevelBonus = 0;

        var theme = Level.Theme;
        var boss = theme.Boss;
        Say(boss == null
            ? $"{theme.Icon} Level {number}, {theme.Name}: eat {Level.FoodGoal} foods, then step into the {Glyphs.Portal} portal."
            : $"{theme.Icon} Level {number}, {theme.Name}: eat {Level.FoodGoal} foods and beat the {boss.Glyph} {boss.Name} to open the {Glyphs.Portal}.");
    }

    private void MovePlayer(Direction direction)
    {
        if (Dizzy > 0)
        {
            direction = direction.Opposite();
        }

        Facing = direction;
        var target = Player.Step(direction);
        if (!Level.Contains(target))
        {
            return;
        }

        var animal = Level.AnimalAt(target);
        if (animal != null)
        {
            BumpInto(animal);
            return;
        }

        ref var tile = ref Level[target];
        switch (tile.Kind)
        {
            case TileKind.Wall:
            case TileKind.Volcano:
                return;
            case TileKind.Ruin:
                if (Weapon == Weapon.Hammer)
                {
                    BreakRuin(target);
                }
                else
                {
                    Say($"{Glyphs.Ruin} A ruin blocks the way. A {Glyphs.Hammer} hammer could break it.");
                }

                return;
            case TileKind.LockedDoor:
                if (Keys > 0)
                {
                    Keys--;
                    tile.Kind = TileKind.OpenDoor;
                    tile.Glyph = Glyphs.Unlocked;
                    Level.UpdateReachable();
                    Say($"{Glyphs.Unlocked} The vault is open!");
                }
                else
                {
                    Say($"{Glyphs.Locked} The vault is locked. Find the {Glyphs.Key} key.");
                }

                return;
            case TileKind.Water when !CanSwim:
                Say($"Too deep to swim. A {Glyphs.Balloon} balloon could carry you over.");
                return;
        }

        Player = target;
        OnPlayerMoved();
    }

    private void OnPlayerMoved()
    {
        PickUp();
        var projectile = Level.Projectiles.Find(p => !p.IsSpent && !p.FromPlayer && p.Position == Player);
        if (projectile != null)
        {
            projectile.IsSpent = true;
            Hurt(1, HitBy(projectile));
        }

        if (Level.Hazards.Exists(hazard => hazard.Kind == HazardKind.Tornado && hazard.Position == Player))
        {
            FlingPlayer();
        }

        if (!IsOver && Player == Level.Portal)
        {
            EnterPortal();
        }
    }

    private void EnterPortal()
    {
        if (PortalIsOpen)
        {
            LevelBonus = Energy + Hearts * 25 + Level.Number * 50;
            Score += LevelBonus;
            LevelComplete = true;
            Say($"{Glyphs.Portal} Level {Level.Number} complete! Bonus +{LevelBonus}");
            return;
        }

        var boss = Boss;
        Say(FoodEaten < Level.FoodGoal
            ? $"{Glyphs.Portal} The portal opens after {Level.FoodGoal - FoodEaten} more food."
            : $"{Glyphs.Portal} The portal stays shut while the {boss!.Type.Glyph} {boss.Type.Name} guards it.");
    }

    private void BumpInto(Animal animal)
    {
        if (!animal.Type.IsHostile)
        {
            // A peaceful animal steps aside: it takes the place of the player.
            if (CanAnimalStand(animal, Player) && CanPlayerStand(animal.Position))
            {
                (animal.Position, Player) = (Player, animal.Position);
                OnPlayerMoved();
            }

            return;
        }

        if (Rampage > 0)
        {
            Damage(animal, animal.Hp);
            return;
        }

        var damage = Weapon switch
        {
            Weapon.Knife => 1,
            Weapon.Hammer => 2,
            _ => 0
        };

        if (damage == 0)
        {
            Hurt(1, $"{animal.Type.Glyph} The {animal.Type.Name} {animal.Type.Attack}! Find a {Glyphs.Knife} knife to fight back.");
            return;
        }

        Damage(animal, damage);
    }

    private void BreakRuin(Position position)
    {
        ref var tile = ref Level[position];
        tile.Kind = TileKind.Ground;
        tile.Glyph = null;
        Score += 10;
        Level.UpdateReachable();
        if (random.Next(100) < 50)
        {
            var found = Pick(LevelGenerator.BonusPool(Level.Theme));
            Level.Items.Add(new Item(found, position));
            Say($"{Glyphs.Hammer} Crash! Something lies in the rubble.");
        }
        else
        {
            Say($"{Glyphs.Hammer} Crash! The ruin falls apart.");
        }
    }

    private void Damage(Animal animal, int amount)
    {
        if (animal.IsDead)
        {
            return;
        }

        animal.Hp -= amount;
        animal.Flash = 3;
        var type = animal.Type;
        if (!animal.IsDead)
        {
            if (type.Behavior == Behavior.Boss)
            {
                Say($"{type.Glyph} The {type.Name} roars! {animal.Hp} more hits.");
            }

            return;
        }

        Score += type.Points;
        if (type.Behavior == Behavior.Boss)
        {
            if (Level.IsFree(animal.Position))
            {
                Level.Items.Add(new Item(Items.Phoenix, animal.Position));
            }

            Say(FoodEaten >= Level.FoodGoal
                ? $"{type.Glyph} The {type.Name} is beaten! +{type.Points} The {Glyphs.Portal} portal is open."
                : $"{type.Glyph} The {type.Name} is beaten! +{type.Points} Eat {Level.FoodGoal - FoodEaten} more food to open the {Glyphs.Portal}.");
        }
        else
        {
            Say($"{type.Glyph} The {type.Name} is beaten! +{type.Points}");
        }
    }

    /// <summary>
    /// Takes hearts. Returns false when the player could not be hurt at the moment.
    /// </summary>
    private bool Hurt(int amount, string message)
    {
        if (IsOver || Invulnerable > 0 || Rampage > 0)
        {
            return false;
        }

        Hearts -= amount;
        Invulnerable = HurtTicks;
        Say(message);
        if (Hearts > 0)
        {
            return true;
        }

        if (ExtraLives > 0)
        {
            ExtraLives--;
            Hearts = MaxHearts;
            Invulnerable = HurtTicks * 2;
            Energy = Math.Max(Energy, MaxEnergy / 2);
            Say($"{Glyphs.Phoenix} The phoenix lifts you back up!");
            return true;
        }

        Hearts = 0;
        IsOver = true;
        return true;
    }

    private void PickUp()
    {
        var item = Level.ItemAt(Player);
        if (item == null)
        {
            return;
        }

        Level.Items.Remove(item);
        Collect(item.Type);
    }

    private void Collect(ItemType type)
    {
        var glyph = type.Glyph;
        switch (type.Kind)
        {
            case ItemKind.Food:
                Eat(type, string.Empty);
                break;
            case ItemKind.Pepper:
                FireCharges = Math.Min(FireCapacity, FireCharges + 2);
                Eat(type, $" Hot! {Glyphs.Fire} +2");
                break;
            case ItemKind.Cake:
                Eat(type, " Full of energy!");
                Energy = MaxEnergy;
                break;
            case ItemKind.Drink:
                Score += type.Points;
                Dizzy = DizzyTicks;
                Say($"{glyph} Hic! {Glyphs.Dizzy} The world spins: the controls are reversed for a while.");
                break;
            case ItemKind.Mushroom:
                Score += type.Points;
                Rampage = RampageTicks;
                Say($"{glyph} Rampage! The hunters flee and fall at your touch.");
                break;
            case ItemKind.PoisonMushroom:
                Energy = Math.Min(MaxEnergy, Energy + type.Energy);
                if (!Hurt(1, $"{glyph} Yuck, a poisonous mushroom!"))
                {
                    Say($"{glyph} Yuck, a poisonous mushroom! Luckily it does no harm now.");
                }

                break;
            case ItemKind.Clover:
                if (Hearts < MaxHearts)
                {
                    Hearts++;
                    Say($"{glyph} Lucky! One more {Glyphs.Heart}");
                }
                else
                {
                    Score += 50;
                    Say($"{glyph} Lucky! +50");
                }

                break;
            case ItemKind.Knife:
                TakeWeapon(Weapon.Knife, type, "Bump into a hunter to fight it.");
                break;
            case ItemKind.Hammer:
                TakeWeapon(Weapon.Hammer, type, $"It hits hard and breaks {Glyphs.Ruin} ruins.");
                break;
            case ItemKind.Bow:
                Arrows = Math.Min(ArrowCapacity, Arrows + 5);
                Say($"{glyph} A bow! Arrows: {Arrows}. Press Space to shoot.");
                break;
            case ItemKind.Fire:
                FireCharges = Math.Min(FireCapacity, FireCharges + 3);
                Say($"{glyph} Fire! Charges: {FireCharges}. Press F to breathe fire.");
                break;
            case ItemKind.Wrench:
                Hearts = MaxHearts;
                Say($"{glyph} Patched up: every {Glyphs.Heart} is back.");
                break;
            case ItemKind.Flashlight:
                TakeOnce(HasFlashlight, type, "You see much farther in the dark.");
                HasFlashlight = true;
                break;
            case ItemKind.Key:
                Keys++;
                Say($"{glyph} A key! Find the {Glyphs.Locked} vault.");
                break;
            case ItemKind.Gift:
                OpenGift();
                break;
            case ItemKind.Balloon:
                Float = FloatTicks;
                Say($"{glyph} Up you go! You can float over the water for a while.");
                break;
            case ItemKind.Backpack:
                TakeOnce(HasBackpack, type, "You can carry twice as many arrows and fire charges.");
                HasBackpack = true;
                break;
            case ItemKind.Phoenix:
                ExtraLives++;
                Score += type.Points;
                Say($"{glyph} A phoenix joins you: one more life!");
                break;
        }
    }

    private void Eat(ItemType type, string extra)
    {
        var points = type.Points;
        var energy = type.Energy;
        if (Hero.Perk == Perk.Hoarder)
        {
            points = points * 3 / 2;
            energy = energy * 3 / 2;
        }

        Score += points;
        Energy = Math.Min(MaxEnergy, Energy + energy);
        FoodEaten++;
        var left = Level.FoodGoal - FoodEaten;
        var status = left > 0
            ? $" {left} to go."
            : left == 0 ? (Boss is { } boss ? $" Now beat the {boss.Type.Glyph} {boss.Type.Name}!" : $" The {Glyphs.Portal} portal is open!") : string.Empty;
        Say($"{type.Glyph} Yum, a {type.Name}! +{points}{extra}{status}");
    }

    private void TakeWeapon(Weapon weapon, ItemType type, string hint)
    {
        if (Weapon >= weapon)
        {
            Score += 25;
            Say($"{type.Glyph} Another {type.Name}. +25");
            return;
        }

        Weapon = weapon;
        Say($"{type.Glyph} A {type.Name}! {hint}");
    }

    private void TakeOnce(bool alreadyHas, ItemType type, string hint)
    {
        if (alreadyHas)
        {
            Score += 25;
            Say($"{type.Glyph} Another {type.Name}. +25");
        }
        else
        {
            Say($"{type.Glyph} A {type.Name}! {hint}");
        }
    }

    private void OpenGift()
    {
        var roll = random.Next(100);
        if (roll < 30)
        {
            Score += 100;
            Say($"{Glyphs.Gift} Surprise: 100 points!");
        }
        else if (roll < 50)
        {
            Arrows = Math.Min(ArrowCapacity, Arrows + 5);
            Say($"{Glyphs.Gift} Surprise: arrows! {Glyphs.Bow} {Arrows}");
        }
        else if (roll < 65)
        {
            FireCharges = Math.Min(FireCapacity, FireCharges + 3);
            Say($"{Glyphs.Gift} Surprise: fire! {Glyphs.Fire} {FireCharges}");
        }
        else if (roll < 80)
        {
            Hearts = Math.Min(MaxHearts, Hearts + 1);
            Say($"{Glyphs.Gift} Surprise: a {Glyphs.Heart}");
        }
        else if (roll < 90)
        {
            Rampage = RampageTicks;
            Say($"{Glyphs.Gift} Surprise: a {Glyphs.Mushroom} rampage!");
        }
        else if (roll < 96)
        {
            Energy = MaxEnergy;
            Say($"{Glyphs.Gift} Surprise: a {Glyphs.Cake} cake, full energy!");
        }
        else
        {
            ExtraLives++;
            Say($"{Glyphs.Gift} Surprise: a {Glyphs.Phoenix} phoenix, one more life!");
        }
    }

    private void Shoot()
    {
        if (Arrows == 0)
        {
            Say($"No arrows. Find a {Glyphs.Bow} bow.");
            return;
        }

        Arrows--;
        Launch(ProjectileKind.Arrow, 12);
    }

    private void BreatheFire()
    {
        if (FireCharges == 0)
        {
            Say($"No fire. Find a {Glyphs.Fire} fire or a {Glyphs.HotPepper} pepper.");
            return;
        }

        FireCharges--;
        Launch(ProjectileKind.Fire, 6);
    }

    private void Launch(ProjectileKind kind, int range)
    {
        var (dx, dy) = Facing.Delta();
        Level.Projectiles.Add(new Projectile(kind, Player, dx, dy, range));
    }

    private void UpdateProjectiles()
    {
        foreach (var projectile in Level.Projectiles.ToArray())
        {
            for (var step = 0; step < projectile.Speed && !projectile.IsSpent; step++)
            {
                StepProjectile(projectile);
            }
        }

        Level.Projectiles.RemoveAll(projectile => projectile.IsSpent);
    }

    private void StepProjectile(Projectile projectile)
    {
        var next = projectile.Position.Offset(projectile.Dx, projectile.Dy);
        if (projectile.Range <= 0 || !Level.Contains(next) || Level[next].BlocksProjectiles)
        {
            projectile.IsSpent = true;
            return;
        }

        projectile.Position = next;
        projectile.Range--;
        if (!projectile.FromPlayer)
        {
            if (next == Player)
            {
                projectile.IsSpent = true;
                Hurt(1, HitBy(projectile));
            }

            return;
        }

        ref var tile = ref Level[next];
        if (projectile.Kind == ProjectileKind.Fire && tile.Kind == TileKind.TallGrass)
        {
            tile.Kind = TileKind.Ground;
            tile.Glyph = null;
        }

        var animal = Level.AnimalAt(next);
        if (animal != null)
        {
            projectile.IsSpent = true;
            if (animal.Type.IsHostile)
            {
                Damage(animal, projectile.Damage);
            }
        }
    }

    private static string HitBy(Projectile projectile) =>
        projectile.Kind == ProjectileKind.Lava ? $"{Glyphs.Volcano} Hot lava!" : $"{Glyphs.Dragon} Dragon fire!";

    private void UpdateAnimals()
    {
        foreach (var animal in Level.Animals.ToArray())
        {
            if (animal.IsDead)
            {
                continue;
            }

            if (animal.Flash > 0)
            {
                animal.Flash--;
            }

            if (animal.Type.Behavior == Behavior.Boss)
            {
                BreatheDragonFire(animal);
            }

            animal.MoveTimer--;
            if (animal.MoveTimer > 0)
            {
                continue;
            }

            animal.MoveTimer = MoveDelay(animal.Type);
            if (animal.Type.IsHostile)
            {
                Hunt(animal);
            }
            else if (random.Next(100) < 45)
            {
                Wander(animal);
            }

            if (IsOver)
            {
                return;
            }
        }
    }

    private int MoveDelay(AnimalType type) =>
        type.IsHostile ? Math.Max(2, type.MoveEvery - Round) : type.MoveEvery + random.Next(3);

    private void Hunt(Animal animal)
    {
        var sees = animal.Position.ChebyshevDistance(Player) <= SightOf(animal);
        if (!sees)
        {
            if (random.Next(100) < 50)
            {
                Wander(animal);
            }

            return;
        }

        if (Rampage > 0 && animal.Type.Behavior != Behavior.Boss)
        {
            StepAway(animal);
            return;
        }

        if (animal.Type.Behavior == Behavior.Swarm && random.Next(100) < 30)
        {
            Wander(animal);
            return;
        }

        StepToward(animal);
    }

    private int SightOf(Animal animal)
    {
        if (animal.Type.Behavior == Behavior.Boss)
        {
            return int.MaxValue;
        }

        if (IsHidden)
        {
            return 1;
        }

        var sight = animal.Type.Sight;
        return Hero.Perk == Perk.Shadow ? Math.Max(2, sight / 2) : sight;
    }

    private void StepToward(Animal animal)
    {
        Position? best = null;
        var bestDistance = int.MaxValue;
        var ties = 0;
        foreach (var direction in Directions.All)
        {
            var next = animal.Position.Step(direction);
            if (next == Player)
            {
                Attack(animal);
                return;
            }

            if (!CanAnimalEnter(animal, next))
            {
                continue;
            }

            var distance = next.ManhattanDistance(Player);
            if (distance < bestDistance)
            {
                best = next;
                bestDistance = distance;
                ties = 1;
            }
            else if (distance == bestDistance && random.Next(++ties) == 0)
            {
                best = next;
            }
        }

        // A step that leads a little farther away is still taken: it helps around a corner.
        if (best is { } target && bestDistance <= animal.Position.ManhattanDistance(Player) + 1)
        {
            MoveAnimal(animal, target);
        }
    }

    private void StepAway(Animal animal)
    {
        Position? best = null;
        var bestDistance = animal.Position.ManhattanDistance(Player);
        foreach (var direction in Directions.All)
        {
            var next = animal.Position.Step(direction);
            if (CanAnimalEnter(animal, next) && next.ManhattanDistance(Player) > bestDistance)
            {
                best = next;
                bestDistance = next.ManhattanDistance(Player);
            }
        }

        if (best is { } target)
        {
            MoveAnimal(animal, target);
        }
    }

    private void Wander(Animal animal)
    {
        var next = animal.Position.Step(Directions.All[random.Next(Directions.All.Length)]);
        if (CanAnimalEnter(animal, next))
        {
            MoveAnimal(animal, next);
        }
    }

    private void Attack(Animal animal)
    {
        if (Rampage > 0)
        {
            Damage(animal, animal.Hp);
            return;
        }

        var damage = animal.Type.Behavior == Behavior.Boss ? 2 : 1;
        Hurt(damage, $"{animal.Type.Glyph} The {animal.Type.Name} {animal.Type.Attack}!");
    }

    private void MoveAnimal(Animal animal, Position target)
    {
        animal.Position = target;
        if (!animal.Type.IsHostile)
        {
            return;
        }

        var projectile = Level.Projectiles.Find(p => !p.IsSpent && p.FromPlayer && p.Position == target);
        if (projectile != null)
        {
            projectile.IsSpent = true;
            Damage(animal, projectile.Damage);
        }
    }

    private bool CanAnimalEnter(Animal animal, Position position) =>
        Level.Contains(position) && position != Player && Level.AnimalAt(position) == null && CanAnimalStand(animal, position);

    /// <summary>
    /// Fish stay in the water, the crocodile can go anywhere but into a wall, and the others stay on land.
    /// No animal stands on the portal, so the way out is never blocked.
    /// </summary>
    private bool CanAnimalStand(Animal animal, Position position)
    {
        var tile = Level[position];
        if (animal.Type.Behavior == Behavior.Swimmer)
        {
            return tile.Kind == TileKind.Water;
        }

        if (position == Level.Portal)
        {
            return false;
        }

        return tile.IsLand || (tile.Kind == TileKind.Water && animal.Type.Amphibious);
    }

    private bool CanPlayerStand(Position position)
    {
        var tile = Level[position];
        return tile.IsLand || (tile.Kind == TileKind.Water && CanSwim);
    }

    private void BreatheDragonFire(Animal dragon)
    {
        dragon.AttackTimer--;
        if (dragon.AttackTimer > 0)
        {
            return;
        }

        dragon.AttackTimer = Math.Max(8, 16 - Round * 2);
        if (dragon.Position.ChebyshevDistance(Player) > 10)
        {
            return;
        }

        var dx = Math.Sign(Player.X - dragon.Position.X);
        var dy = Math.Sign(Player.Y - dragon.Position.Y);
        Level.Projectiles.Add(new Projectile(ProjectileKind.DragonFire, dragon.Position, dx, dy, 12));
    }

    private void UpdateHazards()
    {
        foreach (var hazard in Level.Hazards)
        {
            switch (hazard.Kind)
            {
                case HazardKind.Storm:
                    UpdateStorm(hazard);
                    break;
                case HazardKind.Tornado:
                    UpdateTornado(hazard);
                    break;
                case HazardKind.Volcano:
                    UpdateVolcano(hazard);
                    break;
            }

            if (IsOver)
            {
                return;
            }
        }
    }

    private void UpdateStorm(Hazard storm)
    {
        if (storm.Flash > 0)
        {
            storm.Flash--;
        }

        storm.Countdown--;
        if (storm.Countdown <= 0)
        {
            storm.Countdown = random.Next(20, 32);
            storm.Flash = 2;
            foreach (var animal in Level.Animals)
            {
                if (animal.Type.IsHostile && animal.Position.ChebyshevDistance(storm.Position) <= 1)
                {
                    Damage(animal, 1);
                }
            }

            if (Player.ChebyshevDistance(storm.Position) <= 1)
            {
                Hurt(1, $"{Glyphs.Storm} Struck by lightning!");
            }

            return;
        }

        // The storm stands still while it warns, so the warning is fair.
        if (storm.IsWarning)
        {
            return;
        }

        storm.MoveTimer--;
        if (storm.MoveTimer <= 0)
        {
            storm.MoveTimer = 4;
            Drift(storm, 35);
        }
    }

    private void UpdateTornado(Hazard tornado)
    {
        tornado.MoveTimer--;
        if (tornado.MoveTimer <= 0)
        {
            tornado.MoveTimer = 2;
            Drift(tornado, 45);
        }

        if (tornado.Position == Player)
        {
            FlingPlayer();
        }

        var animal = Level.AnimalAt(tornado.Position);
        if (animal != null && animal.Type.Behavior is Behavior.Grazer or Behavior.Hunter or Behavior.Swarm &&
            Level.TryFindFreeCell(random, _ => true, out var landing))
        {
            animal.Position = landing;
        }
    }

    private void UpdateVolcano(Hazard volcano)
    {
        volcano.Countdown--;
        if (volcano.Countdown > 0)
        {
            return;
        }

        volcano.Countdown = random.Next(35, 60) - Round * 5;
        var bombs = Math.Min(Directions.Compass.Length, 3 + random.Next(3) + Round);
        foreach (var (dx, dy) in Directions.Compass.OrderBy(_ => random.Next()).Take(bombs))
        {
            Level.Projectiles.Add(new Projectile(ProjectileKind.Lava, volcano.Position, dx, dy, random.Next(3, 8)));
        }

        if (volcano.Position.ChebyshevDistance(Player) <= 12)
        {
            Say($"{Glyphs.Volcano} The volcano erupts!");
        }
    }

    /// <summary>
    /// Moves a storm or a tornado one cell, toward the player with the given chance in percent, randomly otherwise.
    /// They fly, so they go over anything but a volcano.
    /// </summary>
    private void Drift(Hazard hazard, int towardPlayer)
    {
        var direction = random.Next(100) < towardPlayer
            ? Directions.Toward(hazard.Position, Player)
            : Directions.All[random.Next(Directions.All.Length)];
        var next = hazard.Position.Step(direction);
        if (direction != Direction.None && Level.Contains(next) && Level[next].Kind != TileKind.Volcano &&
            !Level.Hazards.Exists(other => other != hazard && other.Position == next))
        {
            hazard.Position = next;
        }
    }

    private void FlingPlayer()
    {
        var from = Player;
        if (!Level.TryFindFreeCell(random, p => p.ManhattanDistance(from) >= 8, out var landing) &&
            !Level.TryFindFreeCell(random, p => p != from, out landing))
        {
            return;
        }

        Player = landing;
        Invulnerable = Math.Max(Invulnerable, 8);
        Say($"{Glyphs.Tornado} Whoosh! The tornado throws you across the wilds.");
    }

    private void UpdateStatus()
    {
        if (Invulnerable > 0)
        {
            Invulnerable--;
        }

        if (Dizzy > 0 && --Dizzy == 0)
        {
            Say($"{Glyphs.Dizzy} Your head clears.");
        }

        if (Rampage > 0 && --Rampage == 0)
        {
            Say($"{Glyphs.Mushroom} The rampage is over.");
        }

        if (Float > 0)
        {
            Float--;
            if (Float == 30)
            {
                Say($"{Glyphs.Balloon} The balloon is losing air!");
            }
            else if (Float == 0 && Level[Player].Kind == TileKind.Water && !CanSwim)
            {
                SplashDown();
            }
        }

        if (Tick % EnergyDrainTicks == 0 && Energy > 0)
        {
            Energy--;
        }

        if (Energy == 0 && Tick % StarvingTicks == 0)
        {
            Hurt(1, "You are starving! Find something to eat.");
        }

        if (Tick % 20 == 0 && Level.Items.Count(item => item.Type.IsFood) < FoodOnMap)
        {
            Spawn(Pick(Level.Theme.Foods));
        }

        if (Tick % 100 == 0 && Level.Items.Count(item => !item.Type.IsFood && !Level.VaultInterior.Contains(item.Position)) < BonusOnMap)
        {
            Spawn(Pick(LevelGenerator.BonusPool(Level.Theme)));
        }

        if (Tick % 150 == 0 && Level.Animals.Count(animal => animal.Type.IsHostile && animal.Type.Behavior != Behavior.Boss) < Level.HunterCount &&
            Level.TryFindFreeCell(random, p => p.ManhattanDistance(Player) >= 12, out var den))
        {
            Level.Animals.Add(new Animal(Pick(Level.Theme.Hunters), den));
        }
    }

    private void SplashDown()
    {
        var shore = Level.FindNearest(Player, p => Level[p].IsLand && Level.AnimalAt(p) == null && p != Level.Portal);
        if (shore is { } land)
        {
            Player = land;
            PickUp();
        }

        if (!Hurt(1, $"{Glyphs.Balloon} Pop! You fall into the water and swim ashore."))
        {
            Say($"{Glyphs.Balloon} Pop! You fall into the water and swim ashore.");
        }
    }

    private void Spawn(ItemType type)
    {
        if (Level.TryFindFreeCell(random, p => p.ManhattanDistance(Player) >= 3, out var position))
        {
            Level.Items.Add(new Item(type, position));
        }
    }

    private T Pick<T>(IReadOnlyList<T> values) => values[random.Next(values.Count)];
}
