namespace Wayfarer.Battle
{
    /// Animator states of a unit model (named after the KayKit clips) and which one each ability
    /// plays. Wayfarer > Build Unit Models makes a controller with exactly these states.
    public static class UnitAnims
    {
        public const string RestParam = "rest";       // int: what a one-shot returns to
        public const int RestIdle = 0, RestGuard = 1, RestSit = 2;

        public const string Idle = "Idle", Walk = "Walking_A", Guarding = "Blocking", Sitting = "Sit_Floor_Idle";
        public const string Hit = "Hit_A", BlockHit = "Block_Hit", Block = "Block", Death = "Death_A";
        public const string SitDown = "Sit_Floor_Down", StandUp = "Sit_Floor_StandUp";
        public const string Chop = "1H_Melee_Attack_Chop", Slice = "1H_Melee_Attack_Slice_Diagonal",
                            Stab = "1H_Melee_Attack_Stab", DualStab = "Dualwield_Melee_Attack_Stab",
                            Shoot = "1H_Ranged_Shoot", SpellShoot = "Spellcast_Shoot", SpellRaise = "Spellcast_Raise",
                            SpellLong = "Spellcast_Long", Cheer = "Cheer", Interact = "Interact", Dodge = "Dodge_Forward";

        /// Running (the hero on the map); a loop with no way back of its own, like Walk.
        public const string Run = "Running_A";

        /// States that loop; a unit stays in them until told otherwise.
        public static readonly string[] Resting = { Idle, Walk, Guarding, Sitting };

        /// States that play once and go back to the rest state (by the `rest` parameter).
        public static readonly string[] OneShot =
            { Hit, BlockHit, Block, StandUp, Chop, Slice, Stab, DualStab, Shoot, SpellShoot, SpellRaise, SpellLong, Cheer, Interact, Dodge };

        /// States that play once and hold their last pose (the unit leaves the battle after them).
        public static readonly string[] Final = { Death, SitDown };

        /// What a unit does when it uses an ability (tactics/data/abilities.json names).
        public static string ForAbility(string ability) => ability switch
        {
            "sword" or "club" => Chop,
            "heavy" => Slice,
            "dagger" => DualStab,
            "backstab" => Stab,
            "bow" => Shoot,
            "lightning" => SpellShoot,
            "fire_wave" => SpellRaise,
            "block" or "defend" => Block,
            "challenge" => Cheer,
            "calm" => Interact,
            "sermon" => SpellRaise,
            "slip" => Dodge,
            "wait" => null,
            _ => Chop,
        };
    }
}
