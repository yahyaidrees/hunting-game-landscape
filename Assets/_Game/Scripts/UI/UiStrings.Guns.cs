namespace Game.UI
{
    /// <summary>The gun rack's words, on the farm and on the hunt's briefing. A gun's own name and line are in its data.</summary>
    public static partial class UiStrings
    {
        public static readonly Str GunsButton = new Str("guns.button", "Guns");
        public static readonly Str GunsTitle = new Str("guns.title", "The gun rack");

        // the bars, longer is better
        public static readonly Str GunDamage = new Str("guns.damage", "Damage");
        public static readonly Str GunRange = new Str("guns.range", "Range");
        public static readonly Str GunSteadiness = new Str("guns.steadiness", "Steadiness");
        public static readonly Str GunReload = new Str("guns.reload", "Reloading");
        public static readonly Str GunQuiet = new Str("guns.quiet", "Quietness");
        public static Str[] GunBars => new[] { GunDamage, GunRange, GunSteadiness, GunReload, GunQuiet };
        public static readonly Str GunCompare = new Str("guns.compare", "Mark: the gun in your hands");
        public static readonly Str GunFacts = new Str("guns.facts", "{0}x scope   ·   {1} rounds");

        // what a gun is to the player, and what to do about it
        public static readonly Str GunInHand = new Str("guns.in_hand", "In your hands");
        public static readonly Str GunYours = new Str("guns.yours", "Yours");
        public static readonly Str GunReward = new Str("guns.reward", "A reward");
        public static readonly Str GunNeedLevel = new Str("guns.need_level", "Opens at hunter level {0}. You are at level {1}.");
        public static readonly Str GunTake = new Str("guns.take", "Take it along");
        public static readonly Str GunBuy = new Str("guns.buy", "Buy   {0}");

        public static readonly Str GunTaken = new Str("guns.taken", "{0}: you take it on your hunts now.");
        public static readonly Str GunBought = new Str("guns.bought", "{0} is yours. You take it on your hunts now.");
        public static readonly Str GunCoinsShort = new Str("guns.coins_short", "You need {0} more coins. Hunts and the farm bring them in.");
    }
}
