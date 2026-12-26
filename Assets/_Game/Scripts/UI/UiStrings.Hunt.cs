namespace Game.UI
{
    /// <summary>The hunt screen's words (2026-12-25, when it got its final look): the names under the buttons, the readouts,
    /// the messages, the tutorial's instructions, the cards and the pause menu.</summary>
    public static partial class UiStrings
    {
        // under the round buttons
        public static readonly Str HudFire = new Str("hud.fire", "Fire");
        public static readonly Str HudScope = new Str("hud.scope", "Scope");
        public static readonly Str HudCrouch = new Str("hud.crouch", "Crouch");
        public static readonly Str HudStand = new Str("hud.stand", "Stand");
        public static readonly Str HudReload = new Str("hud.reload", "Reload");
        public static readonly Str HudBreath = new Str("hud.breath", "Breath");
        public static readonly Str HudSense = new Str("hud.sense", "Sense");
        public static readonly Str HudCall = new Str("hud.call", "Call");
        public static readonly Str HudWindChecker = new Str("hud.wind_checker", "Wind");
        public static readonly Str HudInspect = new Str("hud.inspect", "Inspect");
        public static readonly Str HudAmmo = new Str("hud.ammo", "{0} / {1}");

        // the noise the hunter makes, the wind
        public static readonly Str NoiseQuiet = new Str("hud.noise_quiet", "Quiet");
        public static readonly Str NoiseNoticeable = new Str("hud.noise_noticeable", "Noticeable");
        public static readonly Str NoiseLoud = new Str("hud.noise_loud", "Loud");
        public static readonly Str WindInFace = new Str("hud.wind_in_face", "Wind in your face");
        public static readonly Str WindAcross = new Str("hud.wind_across", "Crosswind");
        public static readonly Str WindAtBack = new Str("hud.wind_at_back", "Wind at your back");

        // the alarm calls
        public static readonly Str AlarmYouFlushed = new Str("hud.alarm_you", "You flushed birds");
        public static readonly Str AlarmFlushed = new Str("hud.alarm_flushed", "Birds flew up");
        public static readonly Str AlarmCall = new Str("hud.alarm_call", "Bird alarm call");

        // what just happened
        public static readonly Str MsgMissed = new Str("hunt.missed", "Missed.");
        public static readonly Str MsgMissedGround = new Str("hunt.missed_ground", "Missed. The shot hit the ground at {0} m.");
        public static readonly Str MsgEmpty = new Str("hunt.empty", "Empty. Reload.");
        public static readonly Str MsgCleanKill = new Str("hunt.clean_kill", "Clean kill: a heart and lung shot at {0} m. The farm is safe tonight.");
        public static readonly Str MsgKill = new Str("hunt.kill", "The {0} is down ({1} hit, {2} m).");
        public static readonly Str MsgWounded = new Str("hunt.wounded", "Hit, but not a vital shot. The {0} is wounded: follow the blood trail.");
        public static readonly Str MsgWoundedLeg = new Str("hunt.wounded_leg", "Leg hit. The {0} is limping away: follow the blood trail.");
        public static readonly Str MsgCharging = new Str("hunt.charging", "The wounded {0} is charging!");
        public static readonly Str MsgRecovered = new Str("hunt.recovered", "The {0} recovered from its wound and escaped.");
        public static readonly Str MsgRanOff = new Str("hunt.ran_off", "The {0} ran off.");
        public static readonly Str MsgKnockedDown = new Str("hunt.knocked_down", "The {0} knocked you down. It is running again.");
        public static readonly Str MsgAnimal = new Str("hunt.animal", "animal");
        public static readonly Str ZoneBody = new Str("hunt.zone_body", "body");
        public static readonly Str ZoneVital = new Str("hunt.zone_vital", "vital");
        public static readonly Str ZoneHead = new Str("hunt.zone_head", "head");
        public static readonly Str ZoneLeg = new Str("hunt.zone_leg", "leg");

        public static string Zone(Game.Core.Combat.HitZone z) => z switch
        {
            Game.Core.Combat.HitZone.Vital => ZoneVital.Text,
            Game.Core.Combat.HitZone.Head => ZoneHead.Text,
            Game.Core.Combat.HitZone.Leg => ZoneLeg.Text,
            _ => ZoneBody.Text,
        };

        // the hunter's map
        public static readonly Str MapTitle = new Str("map.title", "Hunter's map");
        public static readonly Str MapYou = new Str("map.you", "You");
        public static readonly Str MapSign = new Str("map.sign", "Sign read");
        public static readonly Str MapTrail = new Str("map.trail", "Trail");

        // the tutorial, one instruction at a time
        public static readonly Str CoachMove = new Str("coach.move", "Use the stick to walk");
        public static readonly Str CoachLook = new Str("coach.look", "Swipe the right side of the screen to look around");
        public static readonly Str CoachRead = new Str("coach.read", "Walk into a glowing ring to read the sign");
        public static readonly Str CoachFollow = new Str("coach.follow", "Follow the marker to the next sign");
        public static readonly Str CoachMap = new Str("coach.map", "Tap the map to see the trail you have read");
        public static readonly Str CoachCrouch = new Str("coach.crouch", "Tap Crouch to move quietly");
        public static readonly Str CoachApproach = new Str("coach.approach", "Move slowly toward the wolf. Keep the wind in your face");
        public static readonly Str CoachAgain = new Str("coach.again", "It ran, but not far. Follow the marker and get close again");
        public static readonly Str CoachScope = new Str("coach.scope", "Tap Scope to aim");
        public static readonly Str CoachFire = new Str("coach.fire", "Hold Breath to steady your aim, then tap Fire");
        public static readonly Str CoachBlood = new Str("coach.blood", "Follow the blood drops to the wolf");
        public static readonly Str CoachFinish = new Str("coach.finish", "It is hurt. Tap Scope and finish it");
        public static readonly Str CoachRescue = new Str("coach.rescue", "The goat is alive. Walk to it to carry it home");
        public static readonly Str CoachMedicine = new Str("coach.medicine", "Fetch the medicine from the farmhouse porch");
        public static readonly Str CoachTreat = new Str("coach.treat", "Take the medicine to the goat in the shelter");
        public static readonly Str CoachSkip = new Str("coach.skip", "Skip tips");

        // the two cards
        public static readonly Str BriefStart = new Str("brief.start", "Start hunt");
        public static readonly Str BriefGunChange = new Str("brief.gun_change", "Change");
        public static readonly Str ResultTime = new Str("result.time", "Time");
        public static readonly Str ResultClues = new Str("result.clues", "Clues");
        public static readonly Str ResultShots = new Str("result.shots", "Shots");
        public static readonly Str ResultDistance = new Str("result.distance", "Distance");
        public static readonly Str CountOf = new Str("result.count_of", "{0} of {1}");
        public static readonly Str Metres = new Str("result.metres", "{0} m");

        // the pause menu
        public static readonly Str PauseTitle = new Str("pause.title", "Paused");
        public static readonly Str PauseResume = new Str("pause.resume", "Resume");
        public static readonly Str PauseDone = new Str("pause.done", "Done");
        public static readonly Str PauseRestart = new Str("pause.restart", "Restart hunt");
        public static readonly Str PauseLeave = new Str("pause.leave", "Leave hunt");
        public static readonly Str PauseLeaveSure = new Str("pause.leave_sure", "Tap again to leave");

        // cutscenes
        public static readonly Str CutsceneSkip = new Str("cutscene.skip", "Skip");
    }
}
