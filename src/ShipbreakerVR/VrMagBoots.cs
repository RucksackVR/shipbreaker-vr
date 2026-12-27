using UnityEngine;

namespace ShipbreakerVR
{
    // Magnetic boots (Raik, 2026-12-09, release 0.35.0): X with a free left hand switches them on and off. On, one still
    // flies; once the soles come within Reach of a surface the feet point at, they hold to it: the body turns upright to
    // the surface and stands on it, moving with it.
    // Which surface: the way the feet point comes before how near it is (Raik: close by a wall but turned to the floor,
    // tipped 15 degrees forward, the boots go to the floor, even with the side of the boots against the wall). Rays
    // from the head in a cone around the body's down find surfaces; one counts only if it faces the body within
    // MostTilt, and of those within reach the best facing one wins. Only fixed things: no body, a kinematic one or one of
    // FixedMass at least.
    // Held: the body's speed is the surface's at the feet, plus walking, and the body is kept at standing height. The
    // surface under the feet is looked for again each step; one turned within Follow of it is followed, the body turning
    // over smoothly (AlignTime). While held the sticks no longer pitch or roll (VrControls): the right stick only turns
    // around the surface's up, the left stick walks.
    // Standing height and crouching (Raik, 2026-12-10: crouching for real pushed him up again at half bent knees): the
    // height is held for where the tracked head would be standing tall (the highest the head has been since the boots
    // went on, standY), not for the head itself, and never for the game's camera, which does not move with the real
    // head. So crouching for real lowers the head and the hips (VrTorso keeps the neck below the tracked head) while
    // the body stays, and the knees bend over the planted feet.
    // Down to the floor (Raik, 2026-12-10, crouching on the hull in front of an airlock's switch: "in the game as for
    // real"): the body never gives way upwards any more (it did below MinHip, some 66 cm of crouch, which kept the
    // hands off the floor). Where the head comes lower than the folded legs allow, the model bends forward at the neck
    // instead (BendFor, applied by VrTorso; with body tracking the real spine's bend, made as large), its hips staying
    // HipFloor above the surface; the feet stay below where the hips were before bending (HipsLeaned).
    // After climbing (the same day: over a bulkhead's sill by the hands, set down behind it, he arrived "half
    // crouched" though standing for real): while a hand holds on the boots leave the body alone, and afterwards the
    // surface stood on was still the plane from before, which a floor more than a step higher never replaced; the feet
    // stood on the real floor, the body was held for the old one, so the knees stayed bent. Now the surface under the
    // feet is taken anew once the hands let go (Reseat; none within reach lets the boots go), and a floor found higher
    // than a step for AdoptAfter is taken too. And standing tall is no longer the highest the head has ever been: within
    // StandBand of it the reference comes down to the head again (StandRelax), so a stretch or a look up does not leave
    // one a few centimeters crouched for good (his log: 5 to 9 cm while walking).
    // Menus (the same day): the boots stay on through the pause menu; only a new shift or leaving it switches them off.
    // Walking (2026-12-10, Raik: slow, the suit is sluggish; then: a little faster, a setting for it, and the legs must
    // go ahead instead of trailing the upper body): the left stick, along where the head looks, at most
    // Steuerung/Laufgeschwindigkeit, slower crouched, speeding up and slowing down over half a second or so. Edges stop
    // it: where no surface is found ahead under the feet, the walk does not go on that way.
    // The legs: a foot stands below its hip, a hip's width apart (the model's bind pose has them spread, 40 cm at the
    // ankles), on a heading of its own that follows the body only once it has turned well away (FeetTurnFrom). Held,
    // each foot is planted in the surface's space and steps as in a walk: it lifts once it is half a stride behind its
    // hip and lands half a stride ahead of where the hip will be then (Landing; before, it landed behind the hip), the
    // two taking turns with a short rest between; the first step goes at once when the stick is pushed, on the side
    // walked to. The knee bends towards where the foot points, a little outwards, more so crouched (two bones, the
    // suit's own lengths). The soles from the suit's mesh: its lowest point around the ankle in the bind pose.
    // Sideways (Raik, 2026-12-10: walking to the right, the left leg went through the right one): a foot never lands
    // nearer than LeastApart to the other on its own side (KeptApart), so the leading foot steps out and the other
    // closes up beside it; such steps are short and quick (SideSwing) and the sideways part of the walk slower
    // (SideSpeed), as short steps only carry so far.
    // Only below HoldSpeed against the surface do the boots take hold (Raik, 2026-12-10: 3.5 m/s, a safe speed; the
    // HUD's speed bar is green up to it while the boots are on, VrHudBars).
    // From plate to plate (Raik, the same day: walking the hull's large plates, over their edges "the physics freaks out
    // and the legs do not know where to go"; his log had the feet 3.5 m apart): the feet were kept in the space of the
    // collider stood on, and every plate is a collider of its own, so each change threw them about. They are kept in
    // the space of what carries the surface now (its rigidbody, the ship) and taken over when that changes. The surface
    // under the feet is followed smoothly (SurfaceTime) and only up or down a step (StepHeight): a lower deck found
    // beside an edge no longer pulls the body down to it. A planted foot stays where it was set down, not on the
    // plane followed.
    // A straight leg reaches only some 12 cm ahead of its hip, so walking, the model's hips sag a few centimeters
    // (HipShift, applied by VrTorso to the model only: the view never moves for it), more the faster; the knees then
    // bend as the hip passes over the foot and stretch at each end of the stride, and a stride is never longer than
    // the legs reach (Reach).
    internal static class VrMagBoots
    {
        // Meters at world scale 1.
        private const float Reach = 0.2f;
        private const float LookFurther = 0.6f;
        private const float SoleGuess = 0.08f;
        // The eyes below the top of the head, and how much more or less than the head the body is lowered at most.
        private const float EyesBelowCrown = 0.11f;
        private const float LeastFloorGain = 0.85f;
        private const float MostFloorGain = 1.4f;
        // The floors meet once the head is this share of the player's eye height down.
        private const float FloorMetBy = 0.4f;
        // The hips come down for a leg that would not reach at this speed (m/s), at most this far, the leg this near
        // to straight.
        private const float ReachSagSpeed = 0.6f;
        private const float MostReachSag = 0.25f;
        private const float ReachStraight = 0.995f;
        // Kneeling (Raik, 2026-12-10: "a second crouch stage: going lower still, reaching for the floor with one arm, he
        // goes down on that knee; walking then only very, very slowly"). The knee joint and the ankle joint above the
        // surface with the shin lying on it and the foot stretched back (from the suit's file: the shin's front is
        // 16 cm ahead of the knee joint, the stretched foot's instep at the ankle joint's height), the foot's pitch
        // then, how low the hips go kneeling (above the soles' height standing, as HipFloor), how far around where the
        // knee first reaches the floor the stage switches, how long the knee takes, and the walking speed left.
        private const float KneeLift = 0.165f;
        private const float KneelAnkleLift = 0.1f;
        private const float KneelFootPitch = 175f;
        private const float HipFloorKneeling = 0.19f;
        // Kneeling upright, no hand down at the floor, the hips sit lower (on the heel), so the upper body stays
        // upright: the suit is taller than the player (its eyes 1.83 m up, Raik's 1.67), and with its hips at 0.19 its
        // upper body did not fit below his eyes when he knelt upright (his head 1.05 to 1.08 up) and bent some 35
        // degrees (Raik, 2026-12-11, at the mirror: "while I do not yet go down to the floor with my hand, the avatar's
        // upper body bends forward a little too early"). The hips come up to 0.19 as the lower hand comes down from
        // ReachFrom to ReachBy above the real floor (where the bend was asked for, the same day), over ReachTime.
        // Without a tracked floor or hand they stay at 0.19.
        private const float HipFloorKneelingUpright = 0.12f;
        private const float ReachFrom = 0.4f;
        private const float ReachBy = 0.2f;
        private const float ReachTime = 0.4f;
        // The other leg kneeling, the one set up (Raik, 2026-12-11, pictures at the mirror: "its thigh should be level
        // so the knee points ahead, the foot then only on its ball, the heel lifting; now the foot tries to be right
        // under me and the leg twists; the foot should be a good way further out; and the figure's behind is a little
        // too low, more bending forward"). The thigh level, turned outwards by KneelOut; the shin leaning forward as
        // far as the foot takes flat (FlatLean), then the heel lifts (to MostHeelLift) and the shin leans on with it;
        // only below that the knee comes up. The shin comes straight back from the knee, so the foot stands outwards
        // by as much as the knee does. The toes point outwards by KneelToeOut and stay flat. With that the hips'
        // floor kneeling is 19 cm (12 before): the model bends forward sooner.
        private const float KneelOut = 32f;
        private const float KneelToeOut = 15f;
        private const float FlatLean = 35f;
        // 35, not 45: with the shin 80 degrees forward the knee is bent 170 degrees, and the models chat measured
        // (2026-12-11) that the suit's cloth above the knee pad stretches steeply beyond 160; at 35 the knee stays at
        // 160 and comes up 6 degrees at the lowest the hips go kneeling.
        private const float MostHeelLift = 35f;
        private const float BallGuess = 0.16f;
        private const float KneelBand = 0.03f;
        private const float KneelTime = 0.45f;
        private const float KneelSpeed = 0.15f;
        // Moving on one knee the set-up foot shuffles (Raik, 2026-12-13: "small shuffling steps with the foot set up,
        // pushed ahead a little as one moves; the knee may just drag over the floor"): it stays where it stands until
        // its place in the pose is ShuffleFrom away, then goes there and ShuffleLead further the way walked, in
        // ShuffleSwing seconds, ShuffleLift off the floor. Meters at world scale 1.
        private const float ShuffleFrom = 0.06f;
        private const float ShuffleLead = 0.04f;
        private const float ShuffleSwing = 0.18f;
        private const float ShuffleLift = 0.025f;
        private const float StepLift = 0.08f;
        private const float MinHalfStride = 0.05f;
        // Standing, a foot steps once the hips are this far from over it (Raik, 2026-12-11, of his two pictures leaning
        // to the side: "the feet should follow a little earlier, so that I do not get so far from where I stand with
        // the hips"; 0.2 before). Crouched fully it stays 0.2: reaching about down there does not shuffle the feet.
        private const float StepFromStanding = 0.12f;
        private const float StepFromCrouched = 0.2f;
        // Walking, a foot this far off to the side of its hip steps.
        private const float AsideWalking = 0.12f;
        // Such a step of a standing body is quicker than a slow walk's, so the second foot follows soon.
        private const float StandSwing = 0.45f;
        // Of two feet as far off, the one on the side the hips went to goes first (a side step, not a crossing one):
        // it counts as this much further off, once the hips are LeadFrom to a side.
        private const float LeadFirst = 0.03f;
        private const float LeadFrom = 0.04f;
        private const float CloseStep = 0.06f;
        private const float AheadForEdge = 0.35f;
        private const float FootOutward = 0.015f;
        private const float LeastApart = 0.17f;
        private const float StepHeight = 0.3f;
        // m/s against the surface, as the HUD shows speed (not by the world's scale): faster, the boots do not take hold.
        public const float HoldSpeed = 3.5f;
        // Caught (Raik, 2026-12-10: "switched on and hitting the floor shortly after, they should still work, a second
        // at most; or the button held, so they are prepared and catch me when I touch the floor"): for CatchTime after
        // X switched them on, and as long as X stays held from then, they take hold from CatchReach away instead of
        // Reach. Not faster: the first build also took hold up to 8 m/s then, and Raik: "no, not a higher speed, we
        // stay at 3.5 m/s; but the distance is good."
        private const float CatchTime = 1f;
        private const float CatchReach = 0.35f;
        // How deep below the surface the hanging soles may be for it to be taken, in standing heights (Raik, same day:
        // "coming in a little too low while I stand in the real room, the body has to straighten up all the way":
        // below half a standing height the boots took nothing).
        private const float DeepestHold = 0.85f;
        private const float MinHip = 0.12f;
        private const float HipFloor = 0.24f;
        private const float StandBand = 0.12f;
        // m/s: how fast standing tall comes down to a head a little below it.
        private const float StandRelax = 0.03f;
        // A body leaned by more than this many degrees (tracked or guessed) is bent over: standing tall does not ease.
        private const float BentFrom = 3f;
        // A real jump (Raik, 2026-12-11: standing on the boots he jumped, the body stayed on the floor, and after
        // landing he stood there kneeling by the jump's height, as the head's highest point had become standing tall;
        // "the body could really come off the floor with the jump, in spite of the boots, for the fun of it"). A head
        // rising past standing tall at JumpSpeed (m/s) or faster is one: standing tall stays, and body and feet go up
        // with the head until it is back down. A jump of 10 cm leaves the floor at 1.4 m/s; standing up or on tiptoe is
        // slower, and a hop below that leaves standing tall within StandBand, which comes down by itself. A head still
        // up there after JumpTime (a jump of 40 cm is in the air for 0.6 s) stands that tall after all.
        private const float JumpSpeed = 1.2f;
        private const float JumpTime = 0.9f;
        // The toes point down in the air, in degrees, fully from this high (m).
        private const float JumpToes = 20f;
        private const float JumpToesBy = 0.08f;
        private const float ReseatFurther = 1.2f;
        private const float MostBend = 85f;
        private const float CrouchFull = 0.45f;
        private const float CrouchFullHips = 0.55f;
        // 3 and 9 cm until 2026-12-11 (Raik, watching the walk at the mirror: "as soon as he starts to walk he goes
        // down a little in the knees and the hips, that looks a little unnatural; see that he stays more upright
        // walking"). The stride's reach comes from the foot left behind instead, which rolls onto its ball (HeelFor).
        // 1.5 to 4 cm after that, and Raik again, 2026-12-12: "walking, he still sags a few centimeters now and then; it
        // looks odd from outside, and in first person too the body goes down 3, 4 centimeters again and again". That was
        // this sag coming and going with each walk, and the hips coming down further whenever a leg did not reach its
        // foot (ReachSag). The suit's legs are short (0.79 m from hip to ankle): at 1.25 m/s a stride of a natural
        // step time needs the hips 4 to 5 cm down. Now the hips stay up (at most 1.5 cm, at the fastest walk) and the
        // steps get shorter and quicker instead, as far as the legs reach (SwingFor); what even the quickest step does
        // not cover is the only sag left (WalkSag).
        // Then, the same night, from the model chat with Raik's word to propose it (he had tried longer legs on the
        // model and dropped them, the proportions looked wrong): the missing length from the movement instead.
        // - The hips bob with the step (BobDepth, Bob): up while one leg stands plumb below them, down by what the
        //   stride needs while both feet are on the floor, which is when the legs need their reach. No steady sag.
        // - The foot ahead lands on its heel, the toes up (HeelStrike), and rolls flat (StrikeRoll): its heel reaches
        //   StrikeGain further ahead than a flat foot's, and heel, sole, ball is how a step goes.
        // With both, the natural step time holds up to about 1.25 m/s (123 steps a minute; 153 with neither). The
        // pelvis turning with the step, the third proposal, gives under 2 cm (the hip joints are 10 cm from the
        // middle) and is left out.
        private const float MostBob = 0.055f;
        private const float BobRate = 0.3f;
        private const float BobEase = 0.1f;
        private const float HeelStrike = 17f;
        private const float StrikeRoll = 0.12f;
        private const float StrikeGain = 0.045f;
        // How far behind the ankle the heel touches the floor, in meters at world scale 1.
        private const float HeelBack = 0.07f;
        // How far a planted foot's heel comes up at most, in degrees, for its leg to reach it from a hip gone ahead.
        private const float MostWalkHeel = 40f;
        // A stride is planned this much shorter than the legs reach, and a foot is no quicker in the air than MinSwing.
        private const float StrideMargin = 1.1f;
        private const float MinSwing = 0.24f;
        private const float MostWalkSag = 0.07f;
        // m/s².
        private const float WalkSpeedUp = 1.3f;
        private const float WalkSlowDown = 1.8f;
        // The stick let go or pushed the other way: the body stops at once (Raik, 2026-12-11: "going one way and then
        // pushing the other, the body swings on far past the feet; walking is so slow and the body's tension enough
        // that it stands almost at once and only the feet finish their steps").
        private const float WalkStop = 6f;
        private const float StickDeadzone = 0.2f;
        // The share of the walking speed left fully crouched, and of its sideways part.
        private const float CrouchedSpeed = 0.4f;
        private const float SideSpeed = 0.55f;
        // Degrees.
        public const float MostTilt = 50f;
        // Raik (2026-12-10, slopes on a ship's back, "35 degrees or so, those should be walkable; the change from one
        // plane to the slanted one fluid, it may well take a little longer"): 42 instead of 20, the body turning over
        // no faster than SlopeTurn degrees a second.
        private const float Follow = 42f;
        private const float SlopeTurn = 50f;
        // A step, not a slope (Raik, 2026-12-10, walking over a door: "small edges after which a plane goes on, like
        // the cargo hatches: there I need not change the angle, I can just take a step down as on a stair"). A bend
        // of more than BendFrom under the feet is only turned to if the surface does not lie as before again (within
        // SameAs degrees, no more than StepOver up or down) at one of StepLook meters further the way walked.
        private const float BendFrom = 10f;
        private const float SameAs = 8f;
        private const float StepOver = 0.45f;
        private static readonly float[] StepLook = { 0.3f, 0.6f, 0.9f, 1.2f };
        private const float FeetTurnFrom = 35f;
        private const float FeetTurnSpeed = 120f;
        private const float ToeOut = 6f;
        private const float KneeOut = 8f;
        private const float KneeOutCrouched = 22f;
        private const float FootPitch = 12f;
        private static readonly float[] Cone = { 0f, 20f, 40f };
        private const int Around = 8;
        // Seconds.
        private const float AlignTime = 0.35f;
        private const float HoldTime = 0.12f;
        private const float LegsTime = 0.3f;
        // 0.6 and 0.36, then 0.42 for a slower beat (Raik, 2026-12-13, with the step sound chosen). The same evening:
        // "the steps could be a little longer, that would look cooler": 0.66 and 0.46, at 1 m/s steps of some 62 cm
        // instead of 57, 97 a minute, for which the hips bob up to 5.5 cm (MostBob, 4.5 before).
        private const float SwingSlow = 0.66f;
        private const float SwingFast = 0.46f;
        // The first step of a walk is this quick: the foot is ahead and down before the body has gone far (Raik,
        // 2026-12-13: "first the upper body goes that way and then the steps come after; it has to be at the same
        // time, the steps are what moves, the upper body stays in the middle of them").
        private const float StartSwing = 0.3f;
        // Turned round, a foot in the air lands within this many seconds.
        private const float HurryLanding = 0.15f;
        // Walking backwards a foot lands behind the body on its ball: this share of what the ball reaches further.
        private const float BackLand = 0.75f;
        // The pelvis turns with the step (Raik, the same day: "right foot forward, right hip a little forward, a few
        // degrees"): degrees per meter the right foot is ahead of the left, at most MostPelvis, at PelvisRate a second.
        private const float PelvisPerMeter = 16f;
        private const float MostPelvis = 8f;
        private const float PelvisRate = 60f;
        private const float SideSwing = 0.3f;
        private const float SurfaceTime = 0.2f;
        private const float AdoptAfter = 0.4f;
        private const float StepRest = 0.1f;
        private const float CloseFor = 2f;
        // m/s, kg.
        private const float MostPull = 3f;
        private const float FixedMass = 300f;
        // The legs straight but not locked: the hips this share of the leg's length above the ankles.
        private const float Straight = 0.985f;

        public static bool On { get; private set; }
        // Not while the player is on the platform to fit the tools (VrAdjust): they hold again once back.
        public static bool Attached { get => attached && !VrAdjust.On; private set => attached = value; }
        private static bool attached;
        public static bool Walking => Attached && walk.sqrMagnitude > 1e-4f;
        // From VrTorso: how far the model's hips moved by bending (the body's lean), in the world; the feet stay below
        // where the hips were before.
        public static Vector3 HipsLeaned;

        // How much of the hips' way by a lean the feet stay out of (1: they stay below where the hips were before it,
        // 0: they stay below the hips). A bend the boots ask for, crouched lower than the legs fold, takes the hips
        // back and not the feet. A real, tracked lean of a standing body does the opposite: the hips stay over the feet
        // and the upper body goes (Raik, 2026-12-11: "when I only bend my upper body over, I want the bend in the game
        // and the feet to stay; they went under the headset"). Crouched fully it is as before, as he approved it there.
        internal static float FeetStay(float trackedShare, float crouched) => 1f - Mathf.Clamp01(trackedShare) * (1f - Mathf.Clamp01(crouched));
        public static float FeetStayNow(float trackedShare) => Attached ? FeetStay(trackedShare, Crouched) : 1f;

        // For VrTorso: how far the model bends forward at the neck, in degrees, so that its hips stay HipFloor above the
        // surface with the neck where it is and the spine as long as it is.
        public static float BendFor(Vector3 neck, float spine) =>
            Attached ? BendAngle(Vector3.Dot(neck - surfacePoint, surfaceNormal), spine, soleWorld + Mathf.Lerp(HipFloor, KneelHipFloor(reachingDown), kneel) * VrCamera.WorldScale) : 0f;

        // How low the hips go kneeling, by how far a hand reaches down (0 none, 1 at the floor).
        internal static float KneelHipFloor(float reaching) => Mathf.Lerp(HipFloorKneelingUpright, HipFloorKneeling, Mathf.SmoothStep(0f, 1f, reaching));

        // How far a hand reaches down, by the lower hand's height above the real floor in meters.
        internal static float ReachingDown(float lowerHand) => Mathf.InverseLerp(ReachFrom, ReachBy, lowerHand);

        internal static float BendAngle(float neckHeight, float spine, float hipFloor)
        {
            if (spine <= 1e-4f || neckHeight - spine >= hipFloor) return 0f;
            return Mathf.Min(Mathf.Acos(Mathf.Clamp((neckHeight - hipFloor) / spine, 0f, 1f)) * Mathf.Rad2Deg, MostBend);
        }

        // For VrTorso: where the model's hips go besides following the head (the walking sag), in the world.
        public static Vector3 HipShift => Attached && sag > 0f ? -surfaceNormal * sag : Vector3.zero;

        // For VrTorso: how far the pelvis is turned with the step, in degrees about SurfaceUp (the upper body is not).
        public static float PelvisTurn { get; private set; }
        public static Vector3 SurfaceUp => surfaceNormal;

        // Whether the stick went from one way to more or less the opposite one (both in the world, zero: let go).
        internal static bool TurnsRound(Vector3 before, Vector3 wanted) =>
            before.sqrMagnitude > 1e-6f && wanted.sqrMagnitude > 1e-6f && Vector3.Dot(before.normalized, wanted.normalized) < -0.2f;

        // Whether the set-up foot of a kneeling body takes a shuffle step, its place in the pose `away` meters from
        // where it stands; and where the step goes: that place and a little further the way walked (`walk` in m/s).
        internal static bool Shuffles(float away) => away > ShuffleFrom;
        internal static Vector3 ShuffleTo(Vector3 place, Vector3 walk) =>
            place + (walk.sqrMagnitude > 1e-8f ? walk.normalized * (ShuffleLead * Mathf.Clamp01(walk.magnitude / 0.05f)) : Vector3.zero);

        // The pelvis' turn for the right foot `rightAhead` meters ahead of the left one (along where the feet
        // point): the hip of the foot ahead goes ahead with it, so to the left (negative) for the right foot.
        internal static float PelvisFor(float rightAhead) => -Mathf.Clamp(rightAhead * PelvisPerMeter, -MostPelvis, MostPelvis);

        // How far ahead of its hip (the way walked) a landing foot reaches, and how far behind it a planted one is
        // left. Forwards (`toeward` 1) it lands on its heel, `flat` and the `strike` further, and is left behind on
        // its ball (`onBall`). Backwards (-1) it is the other way round: it lands behind the body on its ball (BackLand
        // of what that reaches further, the rest kept) and is left ahead flat. Sideways (0) flat both ways.
        internal static float AheadReach(float flat, float onBall, float strike, float toeward) =>
            flat + strike * Mathf.Clamp01(toeward) + Mathf.Max(onBall - flat, 0f) * BackLand * Mathf.Clamp01(-toeward);

        internal static float BehindReach(float flat, float onBall, float toeward) =>
            Mathf.Lerp(flat, Mathf.Max(onBall, flat), Mathf.Clamp01(toeward));

        // How much a walk along `way` goes the way the feet point: 1 forwards, -1 backwards, 0 sideways; 1 standing.
        internal static float Toeward(Vector3 way, Vector3 feet)
        {
            if (way.sqrMagnitude < 1e-8f || feet.sqrMagnitude < 1e-8f) return 1f;
            return Vector3.Dot(way.normalized, feet.normalized);
        }

        private static Collider surface;
        private static Rigidbody surfaceBody;
        // What carries the surface: the feet are kept in its space.
        private static Transform frame;
        private static Vector3 lastSet;
        private static float nextTold;
        private static bool climbed;
        private static float higherSince = -1f;
        // Since when nothing firm has been under the feet (review of 0.35.0: a plate cut free or a door gone under them
        // held the body to the old plane in the air until X); -1 while there is.
        private static float lostSince = -1f;
        internal const float LostAfter = 0.5f;
        private static Vector3 surfaceNormal = Vector3.up;
        private static Vector3 surfacePoint;
        // The tracked head from the body, and how far below standing tall it is (world units).
        private static Vector3 eyeOffset;
        private static bool eyeKnown;
        private static float standY;
        // A real jump: its seconds so far (below 0: none), the head's speed upwards and last height in the tracking
        // space, how far body and feet are off the floor with it (world), and its highest point for the log.
        private static float airborne = -1f;
        private static float rising;
        private static float lastY;
        private static float jumpLift;
        private static float jumpPeak;
        // Each foot's length from the ankle to the ball, in the world (0: not measured yet).
        private static readonly float[] BallOf = new float[2];
        // Each planted foot's heel lift last, in degrees, and the share of a swing over which it comes down again.
        private static readonly float[] HeelWas = new float[2];
        private const float HeelDownBy = 0.4f;
        private static bool standKnown;
        private static float crouch;
        // The eyes' height over the soles standing straight (a guess until the legs are found), in the world.
        internal static float StandHeight => standHeight;
        private static float standHeight = 1.75f;
        private static bool heightKnown;
        private static float legLength = 0.8f;
        private static float legs;
        private static float soleWorld = SoleGuess;
        private static int playerId;
        private static float sag;
        // The most a leg fell short of its foot since the last log line, and the most the hips came down for the legs.
        // Which leg kneels (0 left, 1 right, -1 none) and how far down that knee is, 0 to 1; the thigh's length.
        private static int kneeDown = -1;
        private static float kneel;
        // How far the model's hips are below where they stand with straight legs, in the world, without the walking
        // sag; and whether known this frame (LateUpdate).
        private static float hipsDown;
        private static bool hipsDownKnown;
        // How far a hand reaches down to the floor, 0 to 1, smoothed (1 where that is not known).
        private static float reachingDown = 1f;
        private static float thighLength;
        // When X switched the boots on, and whether X has been held since.
        private static float switchedOn = -100f;
        private static bool heldSince;
        // The way last walked, and whether the bend under the feet is being taken as a step.
        private static Vector3 lastWay;
        private static bool overStep;
        private static float stepToldNext;
        private static float fellShort;
        private static float reachedBy;
        private static int dips;
        // The bob's depth now, eased (world).
        private static float bobDepth;
        private static bool dipping;
        private static float dipMost;
        // For the log: the deepest dip's foot, how far it stood behind its hip the way walked, aside of it and below
        // the surface followed (world), and how far that walk went the feet's way; the landings and liftings counted.
        private static int dipFoot;
        private static float dipBehind, dipAside, dipBelow, dipToeward;
        // The set-up foot kneeling: where it stands (the surface's space), and its shuffle step under way.
        private static bool shufflePlaced, shuffling;
        private static Vector3 shuffleLocal, shuffleFromLocal;
        private static float shuffleT;
        private static int landings, liftings;
        private static float landedAhead, liftedBehind;
        private static Vector3 walk;
        private static Vector3 wanted;
        private static bool starting;
        private static bool wasMoving;
        private static float stoppedAt;
        private static bool edgeTold;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static int logs;
        private static float nextLog;

        // The skeleton: the game's leg bones, their bind turns (mesh to bone) and where each joint rests in mesh space
        // (the suit's own if it is worn).
        private static Animator animator;
        private static SkinnedMeshRenderer skin;
        private static Transform[] bindBones;
        private static Matrix4x4[] bindPoses;
        private static readonly Transform[] Upper = new Transform[2];
        private static readonly Transform[] Lower = new Transform[2];
        private static readonly Transform[] Feet = new Transform[2];
        private static readonly Transform[] Toes = new Transform[2];
        private static Quaternion meshFrame = Quaternion.identity;
        private static bool frameKnown;
        private static float soleDrop = -1f;
        private static Mesh soleFrom;

        // The feet: where each stands (in the surface's space, so a moving surface carries it), which way it points, and
        // a step under way.
        private struct Foot
        {
            public bool Placed;
            public Vector3 Local;
            public Vector3 Forward;
            public bool Stepping;
            public Vector3 FromLocal, To;
            public Vector3 FromForward, ToForward;
            // The surface's up where the foot stands, left and lands: a foot lies flat on its own plane across a bend.
            public Vector3 Up, FromUp, ToUp;
            public float T, Swing, Lift;
            // How far the walk of this step goes the way the feet point (1 forwards, -1 backwards).
            public float Toeward;
            // When it last landed, and with its toes how far up (degrees): it rolls flat over StrikeRoll.
            public float Landed, Strike;
        }

        private static readonly Foot[] FootAt = new Foot[2];
        private static Vector3 feetForward;
        private static bool feetKnown;
        private static bool turningFeet;
        private static float stepEnded;
        private static int lastFoot = 1;

        // Whether a surface counts, by how it faces the body's up: within MostTilt.
        internal static bool Faces(Vector3 normal, Vector3 up) => Vector3.Angle(normal, up) <= MostTilt;

        // Of two surfaces, which the boots take: the better facing one, nearness only between alike ones.
        internal static float Score(Vector3 normal, Vector3 up, float soleDistance, float reach) =>
            Vector3.Dot(normal.normalized, up.normalized) - 0.05f * Mathf.Clamp01(Mathf.Abs(soleDistance) / Mathf.Max(reach, 1e-4f));

        // A surface found by a ray to the side is only taken if it also lies under the body: what is below the head
        // along that surface's own normal is `off` meters (world scale 1) from its plane, no more than SamePlane.
        // Raik's log of 2026-12-13: switched on a little above a panel beside a part 31 cm higher, the higher part
        // was taken (its plane "nearer" to the soles, which were below it); he stood on that plane in the air over
        // the panel and every way was "an edge ahead", the panel lying more than a step below it.
        internal static bool UnderTheBody(float off) => Mathf.Abs(off) <= SamePlane;
        private const float SamePlane = 0.1f;

        // The knee of a leg from hip to ankle with these lengths, bent towards `toward` (where the foot points). An ankle
        // out of reach gets a straight leg towards it.
        internal static Vector3 Knee(Vector3 hip, Vector3 ankle, float thigh, float shin, Vector3 toward)
        {
            var line = ankle - hip;
            var d = line.magnitude;
            if (d < 1e-5f) return hip + toward.normalized * thigh;
            var dir = line / d;
            if (d >= thigh + shin) return hip + dir * thigh;
            d = Mathf.Max(d, Mathf.Abs(thigh - shin) + 1e-4f);
            var along = (thigh * thigh - shin * shin + d * d) / (2f * d);
            var across = Mathf.Sqrt(Mathf.Max(thigh * thigh - along * along, 0f));
            var bend = toward - dir * Vector3.Dot(toward, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.Cross(dir, Vector3.right).sqrMagnitude > 1e-6f ? Vector3.Cross(dir, Vector3.right) : Vector3.Cross(dir, Vector3.forward);
            return hip + dir * along + bend.normalized * across;
        }

        // Where a stepping foot is, part `t` of the way: eased along, lifted in an arc.
        internal static Vector3 StepPoint(Vector3 from, Vector3 to, Vector3 up, float lift, float t)
        {
            t = Mathf.Clamp01(t);
            var eased = t * t * (3f - 2f * t);
            return Vector3.Lerp(from, to, eased) + up * (lift * Mathf.Sin(t * Mathf.PI));
        }

        // The stick to a walking velocity along the surface: forward where the head looks, at most `most`.
        internal static Vector3 WalkWanted(Vector2 stick, Vector3 forward, Vector3 right, float most, float deadzone)
        {
            var size = stick.magnitude;
            if (size <= deadzone) return Vector3.zero;
            var share = Mathf.Clamp01((size - deadzone) / (1f - deadzone));
            var way = forward * stick.y + right * stick.x;
            return way.sqrMagnitude > 1e-8f ? way.normalized * (most * share) : Vector3.zero;
        }

        // How far the hips of a standing body go from over a foot before it steps, by how far it is crouched (0 to 1).
        internal static float StandStep(float crouched) => Mathf.Lerp(StepFromStanding, StepFromCrouched, Mathf.Clamp01(crouched));

        // Which foot leads a standing body's step, the hips `toRight` meters to the right of the feet (unscaled): the
        // right one (1), the left one (0), or neither (-1) while they are about over the middle.
        internal static int Leader(float toRight) => toRight > LeadFrom ? 1 : toRight < -LeadFrom ? 0 : -1;

        // How long a foot is in the air, by the walking speed in m/s: quicker steps when faster.
        internal static float SwingTime(float speed) => Mathf.Lerp(SwingSlow, SwingFast, Mathf.Clamp01(speed / 1.4f));

        // For how long a foot's hip travels from the middle of its stance to its lifting (and from its landing to the
        // middle): the other foot's swing and the two rests, halved. Half a stride is the speed times this.
        internal static float HalfStance(float swing) => (swing + 2f * StepRest) * 0.5f;

        // Where a stepping foot lands: below where its hip will be when it lands (`home` going on at `speed` for the
        // `remaining` seconds), and `lead` further on: half a stride at the speed it will have then, as far as the leg
        // reaches (Lead).
        internal static Vector3 Landing(Vector3 home, Vector3 speed, float remaining, Vector3 lead) => home + speed * remaining + lead;

        internal static Vector3 Lead(Vector3 landingSpeed, float halfStance, float reach) => Vector3.ClampMagnitude(landingSpeed * halfStance, reach);

        // The same with what the foot reaches once it is left behind: where that is less than half a stride (walking
        // backwards, flat), the foot lands the further ahead for it, as far as it reaches there. Raik's log of
        // 2026-12-13: backwards the feet landed half a stride ahead and were left up to 36 cm behind, flat, 6 cm more
        // than the legs reach.
        internal static float LeadFor(float stride, float ahead, float behind) => Mathf.Min(Mathf.Max(stride, 2f * stride - behind), ahead);

        internal static Vector3 Lead(Vector3 landingSpeed, float halfStance, float ahead, float behind) =>
            landingSpeed.sqrMagnitude > 1e-10f ? landingSpeed.normalized * LeadFor(landingSpeed.magnitude * halfStance, ahead, behind) : Vector3.zero;

        // A landing place kept on the foot's own side of the other foot (`side` -1 for the left foot, along `right`), at
        // least `least` from it: the feet never cross.
        internal static Vector3 KeptApart(Vector3 to, Vector3 other, Vector3 right, float side, float least)
        {
            var apart = Vector3.Dot(to - other, right) * side;
            return apart >= least ? to : to + right * (side * (least - apart));
        }

        // The sideways part of a walk (along `right`) slowed to `share` of itself.
        internal static Vector3 SlowedSideways(Vector3 wanted, Vector3 right, float share) =>
            wanted - right * (Vector3.Dot(wanted, right) * (1f - share));

        // How far ahead of (or behind) its hip a foot reaches with the leg straight, the hip `height` above the ankle.
        internal static float StrideReach(float leg, float height) => Mathf.Sqrt(Mathf.Max(leg * leg - height * height, 0f)) * 0.95f;

        // A planted foot left behind its hip rolls onto its ball: the heel's lift in degrees that lets a leg of length
        // `leg` reach the ankle, the hip `ahead` of the ball along the foot (negative: behind it), `aside` of it and
        // `height` above the surface, the ankle `ankle` above the sole and `ball` behind the ball. None for a hip
        // behind the ankle, `most` where even that does not reach.
        internal static float HeelFor(float ahead, float aside, float height, float leg, float ankle, float ball, float most)
        {
            if (ahead + ball <= 0f || most <= 0f) return 0f;
            if (HeelGap(0f, ahead, aside, height, ankle, ball) <= leg) return 0f;
            if (HeelGap(most, ahead, aside, height, ankle, ball) >= leg) return most;
            float low = 0f, high = most;
            for (var n = 0; n < 12; n++)
            {
                var mid = (low + high) * 0.5f;
                if (HeelGap(mid, ahead, aside, height, ankle, ball) > leg) low = mid;
                else high = mid;
            }
            return high;
        }

        // From the hip to the ankle of a foot on its ball, the heel lifted by `heel` degrees.
        private static float HeelGap(float heel, float ahead, float aside, float height, float ankle, float ball)
        {
            HeelAnkle(heel, ankle, ball, out var back, out var up);
            return Mathf.Sqrt((ahead + back) * (ahead + back) + aside * aside + (height - up) * (height - up));
        }

        // Where the ankle is with the heel lifted: how far behind the ball and above the surface.
        internal static void HeelAnkle(float heel, float ankle, float ball, out float back, out float up)
        {
            var sin = Mathf.Sin(heel * Mathf.Deg2Rad);
            var cos = Mathf.Cos(heel * Mathf.Deg2Rad);
            back = ball * cos - ankle * sin;
            up = ankle * cos + ball * sin;
        }

        // How far behind its hip a foot on its ball still reaches, the heel lifted as far as it goes: `height` is the
        // hip's above the flat ankle (as StrideReach has it).
        internal static float TrailReach(float leg, float height, float ankle, float ball)
        {
            HeelAnkle(MostWalkHeel, ankle, ball, out var back, out var up);
            return Mathf.Sqrt(Mathf.Max(leg * leg - (height - (up - ankle)) * (height - (up - ankle)), 0f)) * 0.95f + (ball - back);
        }

        // How long a foot is in the air walking at `speed` (m/s) with legs that reach `reach` meters in all, ahead of
        // the hip and behind it: the natural time for the speed, or less where the stride of that time would be longer
        // than the legs reach (a foot stands for the other's swing and two rests, so ahead and behind together are the
        // speed times the swing and two rests).
        internal static float SwingFor(float speed, float reach)
        {
            var natural = SwingTime(speed);
            if (speed <= 0.02f) return natural;
            return Mathf.Clamp(reach / (StrideMargin * speed) - 2f * StepRest, MinSwing, natural);
        }

        // How far the hips come down at each step's two-footed moment, walking at `speed`: what the stride of the
        // natural step time needs beyond what the legs reach with the hips up, at most MostBob. `strike`: how much
        // further ahead the foot landing on its heel reaches. All in meters at world scale 1.
        internal static float BobDepth(float speed, float leg, float hipHeight, float ankle, float ball, float strike)
        {
            if (speed <= 0.02f) return 0f;
            var need = StrideMargin * speed * (SwingTime(speed) + 2f * StepRest);
            if (StrideReach(leg, hipHeight) + strike + TrailReach(leg, hipHeight, ankle, ball) >= need) return 0f;
            float low = 0f, high = MostBob;
            for (var n = 0; n < 10; n++)
            {
                var mid = (low + high) * 0.5f;
                if (StrideReach(leg, hipHeight - mid) + strike + TrailReach(leg, hipHeight - mid, ankle, ball) >= need) high = mid;
                else low = mid;
            }
            return high;
        }

        // The share of the bob's depth the hips are down: all of it with both feet on the floor (`swing` below 0),
        // none with the foot in the air half way (the other leg plumb below the hips).
        internal static float Bob(float swing) => swing < 0f ? 1f : 1f - Mathf.Sin(Mathf.PI * Mathf.Clamp01(swing));

        // How much further ahead a foot landing on its heel reaches at `speed` (m/s): the roll to the sole takes
        // StrikeRoll, in which the hips come that much closer; no more than they do.
        internal static float StrikeReach(float speed) => Mathf.Min(StrikeGain, Mathf.Max(speed, 0f) * StrikeRoll * 0.8f);

        // The toes' lift of a foot in the air, in degrees, by how far its swing is (0 to 1): none in the first half,
        // all of it as it lands.
        internal static float ToesUp(float swing) => swing < 0.5f ? 0f : HeelStrike * Mathf.Sin(Mathf.PI * (Mathf.Clamp01(swing) - 0.5f));

        // How far the hips have to come down walking at `speed` so that even the quickest step is covered: 0 where the
        // legs reach as they are. `hipHeight` above the flat ankle, all in meters at world scale 1.
        internal static float WalkSag(float speed, float leg, float hipHeight, float ankle, float ball)
        {
            if (speed <= 0.02f) return 0f;
            var need = StrideMargin * speed * (MinSwing + 2f * StepRest);
            if (StrideReach(leg, hipHeight) + TrailReach(leg, hipHeight, ankle, ball) >= need) return 0f;
            float low = 0f, high = MostWalkSag;
            for (var n = 0; n < 10; n++)
            {
                var mid = (low + high) * 0.5f;
                if (StrideReach(leg, hipHeight - mid) + TrailReach(leg, hipHeight - mid, ankle, ball) >= need) high = mid;
                else low = mid;
            }
            return high;
        }

        // How much of a crouch the legs take before the body has to give way: the hips down to `minHip` above the ankles.
        internal static float MostCrouch(float leg, float minHip) => Mathf.Max(leg * Straight - minHip, 0f);

        // The real floor (Raik, 2026-12-10: crouching, the game's floor was lower than the real one): the suit stands
        // taller than most players (its eyes some 1.82 m above the soles), so with the head lowered one to one the real
        // hands reach the real floor while the game's is still that difference away. The body is lowered a little
        // more than the head goes down: by the difference between the suit's eye height and the player's
        // (Steuerung/Koerpergroesse less EyesBelowCrown), all of it once the head is FloorMetBy of the player's eye
        // height down, and one to one from there. Standing nothing changes. (First the crouch was only made larger by
        // the two heights' ratio, which met the floors with the head on the floor: in his log, 85 cm down, 8 cm were
        // still left, "a little is still missing to the soles".) `realEyes` 0 or less: one to one.
        internal static float Lowered(float crouch, float standHeight, float realEyes)
        {
            if (realEyes <= 0f || standHeight <= 0f) return crouch;
            var eyes = Mathf.Clamp(realEyes, standHeight / MostFloorGain, standHeight / LeastFloorGain);
            return crouch + (standHeight - eyes) * Mathf.Clamp01(crouch / (FloorMetBy * eyes));
        }

        // How far the body has to be down from standing before a knee reaches the floor: the hips, `standingHip` above
        // the surface standing, no higher than the thigh above the knee lying on it.
        internal static float KneelFrom(float standingHip, float thigh, float kneeLift) => standingHip - (thigh + kneeLift);

        // How far ahead of the hip the knee lies on the floor, the hips `hipHeight` above the surface.
        internal static float KneeAhead(float hipHeight, float thigh, float kneeLift)
        {
            var down = Mathf.Clamp(hipHeight - kneeLift, 0f, thigh);
            return Mathf.Sqrt(Mathf.Max(thigh * thigh - down * down, 0f));
        }

        // How far the surface's up turns towards a surface found `angle` degrees off in this step: as before for a
        // small bend (within SurfaceTime), a slope's at SlopeTurn at most. In degrees.
        internal static float TurnStep(float angle, float dt) =>
            Mathf.Min(angle * (1f - Mathf.Exp(-dt / SurfaceTime)), SlopeTurn * dt);

        // How much lower or higher than a step the surface `ahead` may be found where a slope of `angle` degrees begins.
        internal static float SlopeRise(float angle, float ahead) => ahead * Mathf.Tan(Mathf.Min(angle, Follow) * Mathf.Deg2Rad);

        // Prepared to catch: just switched on, or the button held since.
        internal static bool Catching(float sinceOn, bool held) => held || sinceOn <= CatchTime;

        // From how far the boots take hold (meters at world scale 1).
        internal static float HoldReach(bool catching) => catching ? CatchReach : Reach;

        private static bool Prepared => On && !Attached && Catching(Time.time - switchedOn, heldSince);

        // Whether a surface found further on lies as the one stood on: turned no more than SameAs from it and no more
        // than `step` above or below.
        internal static bool LevelAgain(float angle, float heightOff, float step) => angle <= SameAs && Mathf.Abs(heightOff) <= step;

        // How fast the walk changes, in m/s²: up to speed and down again as before, but to a stop at once when the
        // stick is let go or pushed against the way walked.
        internal static float WalkRate(Vector3 walk, Vector3 wanted)
        {
            if (wanted.sqrMagnitude < 1e-6f || Vector3.Dot(walk, wanted) < 0f) return WalkStop;
            return wanted.sqrMagnitude >= walk.sqrMagnitude ? WalkSpeedUp : WalkSlowDown;
        }

        // The set-up leg kneeling, the hips `hipHeight` above the surface: how far the knee is above the hips (`rise`,
        // degrees of the thigh's slope, 0 for a level thigh), how far the shin leans forward from upright (`lean`) and
        // how far the heel is lifted (`heel`). `ankle`: the ankle above the sole; `ball`: the ball of the foot ahead of
        // the ankle. The foot stands on its ball, so with the heel lifted the ankle is ankle·cos + ball·sin high.
        internal static void SetUpLeg(float hipHeight, float thigh, float shin, float ankle, float ball, out float rise, out float lean, out float heel)
        {
            rise = heel = 0f;
            if (hipHeight >= ankle + shin)
            {
                // The hips above the knee of an upright shin: the thigh slopes down to it.
                lean = 0f;
                rise = -Mathf.Asin(Mathf.Clamp01((hipHeight - ankle - shin) / Mathf.Max(thigh, 1e-4f))) * Mathf.Rad2Deg;
                return;
            }
            if (hipHeight >= ankle + shin * Mathf.Cos(FlatLean * Mathf.Deg2Rad))
            {
                lean = Mathf.Acos(Mathf.Clamp((hipHeight - ankle) / shin, -1f, 1f)) * Mathf.Rad2Deg;
                return;
            }
            // How high the knee is with the heel lifted this far and the shin leaning on with it: lower the further.
            float Knee(float lift) =>
                ankle * Mathf.Cos(lift * Mathf.Deg2Rad) + ball * Mathf.Sin(lift * Mathf.Deg2Rad) + shin * Mathf.Cos((FlatLean + lift) * Mathf.Deg2Rad);
            var lowest = Knee(MostHeelLift);
            if (hipHeight <= lowest)
            {
                heel = MostHeelLift;
                rise = Mathf.Asin(Mathf.Clamp01((lowest - hipHeight) / Mathf.Max(thigh, 1e-4f))) * Mathf.Rad2Deg;
            }
            else
            {
                var from = 0f;
                var to = MostHeelLift;
                for (var k = 0; k < 14; k++)
                {
                    var mid = (from + to) * 0.5f;
                    if (Knee(mid) > hipHeight) from = mid;
                    else to = mid;
                }
                heel = (from + to) * 0.5f;
            }
            lean = FlatLean + heel;
        }

        // How far the hips have to come down for a leg of this length to reach its ankle, the hips `height` above it
        // and `aside` beside it. Standing, the legs are all but straight, so a foot the hips have moved away from
        // would hang short of the floor (Raik, 2026-12-10: "the feet do not always sit on the surface").
        internal static float ReachSag(float height, float aside, float leg) =>
            Mathf.Max(height - Mathf.Sqrt(Mathf.Max(leg * leg - aside * aside, 0f)), 0f);

        // The player's eyes above the real floor standing, at this world scale. With the tracking measured from the
        // floor that is simply how high the head stood (standY): then, crouched far enough, the head is as high above
        // the game's floor as above the real one whatever the player's height (Raik, 2026-12-10: "the height is off
        // again, it needs a calibration"; the setting stood at 175 cm, and his log names the origin mode Floor).
        // Otherwise from the height set (Steuerung/Koerpergroesse).
        private static float RealEyes(float scale) =>
            FloorKnown ? standY * scale : VrSettings.BodyHeight != null ? (VrSettings.BodyHeight.Value * 0.01f - EyesBelowCrown) * scale : 0f;

        // The real floor is known: the tracking is measured from it and the head stands at a height a player has.
        public static bool FloorKnown => VrXr.FloorTracked && standKnown && PlausibleEyes(standY);

        internal static bool PlausibleEyes(float height) => height >= 1.1f && height <= 2.2f;

        // Standing tall, in the tracking space's height: up with the head at once; down to it slowly while the head is
        // only a little below (within StandBand), so a real crouch keeps what it is measured from.
        internal static float StandingTall(float standing, float head, float dt, bool bent = false)
        {
            if (head >= standing) return head;
            // Bent over, the head is lower without the body standing lower: standing tall stays. (It came down to a
            // head held a little forward for a few seconds; straightening up quickly then counted as a jump.)
            if (bent) return standing;
            return standing - head < StandBand ? Mathf.MoveTowards(standing, head, StandRelax * dt) : standing;
        }

        // The same with a real jump: `rising` is the head's speed upwards in m/s, `airborne` the seconds the jump has
        // lasted (below 0: none). In a jump standing tall stays as it is.
        internal static float StandingTall(float standing, float head, float dt, float rising, ref float airborne, bool bent = false)
        {
            if (airborne >= 0f)
            {
                airborne += dt;
                if (head <= standing) airborne = -1f;
                else if (airborne > JumpTime)
                {
                    airborne = -1f;
                    return head;
                }
                else return standing;
            }
            else if (head > standing && rising >= JumpSpeed)
            {
                airborne = 0f;
                return standing;
            }
            return StandingTall(standing, head, dt, bent);
        }

        // Without body tracking: how far the body is bent over, in degrees, guessed from the head alone. The head
        // `ahead` of the middle of the standing feet (any way, along the surface) and lower than standing is a bend:
        // the hips stay over the feet, up to GuessHipsBack behind them. The head lower over the feet is a crouch, no
        // bend; the head ahead at standing height is a step in the room, no bend either: the lean is never more than
        // the head's height explains with the hips at standing height. `eyeHeight` above the surface, `hipStand` the
        // hips' height standing, `torso` from the hips to the eyes, all in meters at world scale 1.
        // Against Raik's tracked bends of 2026-12-11 (24, 40 and 57 degrees with the head 27, 41 and 48 cm ahead) it
        // gives about 25, 37 and 42 with the suit's longer torso. What it cannot tell apart: walking in the room crouched.
        internal static float GuessLean(float ahead, float eyeHeight, float hipStand, float torso)
        {
            if (torso <= 0.1f || ahead <= GuessFrom) return 0f;
            var most = Mathf.Acos(Mathf.Clamp((eyeHeight - hipStand) / torso, -1f, 1f)) * Mathf.Rad2Deg;
            var counted = ahead * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GuessFrom, GuessFull, ahead));
            var wanted = Mathf.Asin(Mathf.Clamp01((counted + GuessHipsBack * Mathf.Clamp01(counted / GuessBackBy)) / torso)) * Mathf.Rad2Deg;
            return Mathf.Min(Mathf.Min(wanted, most), MostGuess);
        }

        private const float GuessFrom = 0.05f;
        private const float GuessFull = 0.15f;
        private const float GuessHipsBack = 0.12f;
        private const float GuessBackBy = 0.3f;
        private const float MostGuess = 75f;
        private const float GuessTime = 0.15f;
        private static Quaternion guessedLean = Quaternion.identity;
        // A tracked lean counts up to this many degrees more than the head's place over the feet explains.
        private const float LeanBeyond = 6f;

        // The most a tracked lean counts, the lean guessed from the head's place over the standing feet being `guessed`.
        public static float LeanWithin(float guessed) => Mathf.Min(guessed + LeanBeyond, MostGuess);

        // For VrTorso, where the body tracking tells nothing: the guessed bend as a turn in the world, eased; none
        // walking by the stick, kneeling, in a jump or off the boots. `eye` and `hips` (before any lean) in the world.
        public static Quaternion GuessedLean(Vector3 eye, Vector3 hips, float dt)
        {
            var target = Quaternion.identity;
            if (Attached && heightKnown && kneeDown < 0 && jumpLift <= 0f && !Walking && FootAt[0].Placed && FootAt[1].Placed)
            {
                var scale = VrCamera.WorldScale;
                var up = surfaceNormal;
                var middle = (World(FootAt[0].Local) + World(FootAt[1].Local)) * 0.5f;
                var off = Vector3.ProjectOnPlane(eye - middle, up);
                var ahead = off.magnitude;
                if (scale > 1e-4f && ahead > 1e-4f)
                {
                    var angle = GuessLean(ahead / scale, Vector3.Dot(eye - surfacePoint, up) / scale, (legLength * Straight + soleWorld) / scale, Vector3.Distance(eye, hips) / scale);
                    if (angle > 0.01f) target = Quaternion.AngleAxis(angle, Vector3.Cross(up, off / ahead));
                }
            }
            guessedLean = Quaternion.Slerp(guessedLean, target, 1f - Mathf.Exp(-dt / GuessTime));
            return Quaternion.Angle(guessedLean, Quaternion.identity) < 0.05f ? Quaternion.identity : guessedLean;
        }

        // From VrFrame, each frame: X switches; where the tracked head is from the body and how far it is down.
        public static void Update()
        {
            // Held on its platform while fitting the tools (VrAdjust): the boots stay as they were.
            if (VrAdjust.On) return;
            var player = VrToolCollide.Player();
            var vr = VrCamera.Instance;
            if (player != null && vr != null)
            {
                // The tracked head, not the game's camera: the camera stays where the game has it while the real head
                // moves away from it (leaning, crouching).
                if (!VrToolModels.TrackingToWorld(vr.transform.localPosition, vr.HeadRotation, out var eye, out _))
                {
                    var cam = LynxCameraController.MainCameraTransform;
                    if (cam != null) eye = cam.position;
                }
                eyeOffset = eye - player.position;
                eyeKnown = true;
                var y = vr.transform.localPosition.y;
                var passed = Time.unscaledDeltaTime;
                if (!standKnown || !On)
                {
                    standY = y;
                    standKnown = true;
                    airborne = -1f;
                    rising = 0f;
                }
                else
                {
                    if (passed > 1e-5f) rising = Mathf.Lerp(rising, (y - lastY) / passed, 0.5f);
                    var before = airborne;
                    standY = StandingTall(standY, y, passed, rising, ref airborne, Quaternion.Angle(VrTorso.Lean, Quaternion.identity) > BentFrom);
                    if (airborne >= 0f) jumpPeak = Mathf.Max(jumpPeak, y - standY);
                    if (before < 0f && airborne >= 0f) jumpPeak = 0f;
                    if (before >= 0f && airborne < 0f && y <= standY && Attached) VrBootSteps.Clamp(surfacePoint, "landing from a jump");
                    if (before >= 0f && airborne < 0f && logs++ < 200)
                        Plugin.Log.LogInfo($"Magnetic boots: a real jump, the head {jumpPeak * 100f:0} cm above standing tall at most, {before:0.00} s long{(y > standY - 1e-4f && y >= standY ? "; the head stayed up, it stands that tall now" : "")}");
                }
                lastY = y;
                crouch = Mathf.Max(standY - y, 0f) * VrCamera.WorldScale;
                jumpLift = airborne >= 0f ? Mathf.Max(y - standY, 0f) * VrCamera.WorldScale : 0f;
            }
            if (!VrXr.IsRunning || !VrSettings.MagBoots.Value || player == null)
            {
                if (On) Switch(false, player == null ? "the shift is left" : "not in play");
                return;
            }
            // Another player's body: a new shift starts with the boots off.
            if (player.GetInstanceID() != playerId)
            {
                playerId = player.GetInstanceID();
                if (On) Switch(false, "a new shift");
            }
            // In a menu (pause) they stay as they are.
            if (!VrAim.Active) return;
            if (!VrInput.Left.Primary.Down) heldSince = false;
            if (VrInput.Left.Primary.Pressed && VrHand.Left.State == HandState.Empty && !VrClimb.TryGetHold(VrInput.Left, out _) && !VrHandDisplay.Open && !VrChargeDisarm.Ringing)
            {
                // The same press is the game's Interact (VrToolInput.Interact): with something to use in view, a kiosk
                // or a door, it is that and not the boots (review of 0.35.0: X used the door and dropped the hold).
                if (Offered())
                {
                    if (logs++ < 200) Plugin.Log.LogInfo("Magnetic boots: X left to the game, it offers something to use");
                    return;
                }
                Switch(!On, "X");
                if (On)
                {
                    switchedOn = Time.time;
                    heldSince = true;
                }
            }
        }

        private static BBI.Unity.Game.InteractionController interaction;
        private static float nextInteractionSearch;

        // Whether the game offers something to use just now (its prompt shows).
        private static bool Offered()
        {
            if (interaction == null && Time.unscaledTime >= nextInteractionSearch)
            {
                nextInteractionSearch = Time.unscaledTime + 1f;
                interaction = Object.FindObjectOfType<BBI.Unity.Game.InteractionController>();
            }
            return interaction != null && interaction.CurrentInteractable != null;
        }

        private static void Switch(bool on, string why)
        {
            On = on;
            if (!on) Detach("switched off");
            VrInput.Left.Buzz(on ? 0.35f : 0.2f, on ? 0.06f : 0.04f);
            if (logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: {(on ? "on" : "off")} ({why}), standing height {standHeight:0.00}{(heightKnown ? "" : " (a guess until the legs are found)")}, soles {(soleDrop >= 0f ? $"{soleDrop * 100f:0} cm below the ankles" : "not yet measured")}");
            // For the floor's calibration: what the tracked heights are measured from, and where head and hands are.
            if (on && logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: {VrXr.TrackingOrigin()}; tracked heights: head {(VrCamera.Instance != null ? VrCamera.Instance.transform.localPosition.y : 0f):0.00}, {TrackedHands()}");
        }

        private static string TrackedHands()
        {
            var left = Vector3.zero;
            var right = Vector3.zero;
            var hasLeft = VrInput.Left.Tracked && VrInput.Left.TryGetPosition(out left);
            var hasRight = VrInput.Right.Tracked && VrInput.Right.TryGetPosition(out right);
            return $"left hand {(hasLeft ? left.y.ToString("0.00") : "-")}, right hand {(hasRight ? right.y.ToString("0.00") : "-")}";
        }

        private static void Detach(string why)
        {
            if (!attached) return;
            Attached = false;
            lostSince = -1f;
            surface = null;
            surfaceBody = null;
            frame = null;
            walk = wanted = Vector3.zero;
            starting = false;
            FootAt[0].Placed = FootAt[1].Placed = false;
            FootAt[0].Stepping = FootAt[1].Stepping = false;
            kneel = 0f;
            kneeDown = -1;
            lastWay = Vector3.zero;
            overStep = false;
            if (logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: let go ({why})");
        }

        // From VrFrame, each physics step.
        public static void FixedUpdate()
        {
            if (!On || VrAdjust.On) return;
            var player = VrToolCollide.Player();
            var vr = VrCamera.Instance;
            if (player == null || vr == null || !eyeKnown) return;
            // Climbing holds the body itself: a hand on something fixed. A loose part in the hand is carried, the boots
            // go on holding and walking (review of 0.35.0: with one in the hand the body glided on over the edge).
            if (HoldsFirm(VrInput.Left) || HoldsFirm(VrInput.Right))
            {
                walk = wanted = Vector3.zero;
                climbed = Attached;
                return;
            }
            var scale = VrCamera.WorldScale;
            var up = vr.Playspace * Vector3.up;
            var eye = player.position + eyeOffset;
            if (!Attached)
            {
                // Flying, the legs hang straight below the hips: the soles the standing height below the head as it is.
                var catching = Prepared;
                if (Seek(player, eye, up, scale, HoldReach(catching) * scale, out var hit, out var sole))
                {
                    // Only below a safe speed against the surface, prepared to catch or not.
                    var against = (player.velocity - (hit.rigidbody != null ? hit.rigidbody.GetPointVelocity(hit.point) : Vector3.zero)).magnitude;
                    if (against > HoldSpeed * scale)
                    {
                        if (Time.time >= nextTold && logs++ < 200)
                        {
                            nextTold = Time.time + 2f;
                            Plugin.Log.LogInfo($"Magnetic boots: a surface in reach, but {against / scale:0.0} m/s against it is too fast to take hold (up to {HoldSpeed:0.0})");
                        }
                        return;
                    }
                    if (catching && sole > Reach && logs++ < 200)
                        Plugin.Log.LogInfo($"Magnetic boots: caught from {sole * 100f:0} cm ({(heldSince ? "X held" : $"{Time.time - switchedOn:0.0} s after switching on")})");
                    Attached = true;
                    lostSince = -1f;
                    VrBootSteps.Clamp(hit.point, "taking hold");
                    SetSurface(hit.collider, hit.rigidbody);
                    lastSet = player.velocity;
                    surfaceNormal = hit.normal;
                    surfacePoint = hit.point;
                    walk = wanted = Vector3.zero;
                    starting = false;
                    edgeTold = false;
                    VrInput.Left.Buzz(0.7f, 0.08f);
                    VrInput.Right.Buzz(0.7f, 0.08f);
                    if (logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: hold to '{VrUtil.Path(hit.collider.transform)}' ({(hit.rigidbody != null ? $"{hit.rigidbody.mass:0} kg" : "fixed")}), soles {sole * 100f:0} cm off, surface {Vector3.Angle(hit.normal, up):0}° off the body's up, the head {crouch / scale * 100f:0} cm below standing tall; {SeenAgainst(hit)}");
                }
                return;
            }
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy)
            {
                Detach("its surface is gone");
                return;
            }
            // The hands let go after climbing: wherever that led, the surface under the feet is taken anew.
            if (climbed)
            {
                climbed = false;
                if (Nearest(player, eye, -surfaceNormal, standHeight + ReseatFurther * scale, out var below) && Fixed(below.rigidbody) && Vector3.Angle(below.normal, surfaceNormal) <= MostTilt)
                    Reseat(below, "after climbing");
                else
                {
                    Detach("nothing under the feet after climbing");
                    return;
                }
            }
            // Something in the way pushed the body off what the boots set: told, to find what does that.
            var pushed = (player.velocity - lastSet).magnitude;
            if (pushed > 0.5f * scale && Time.time >= nextTold && logs++ < 200)
            {
                nextTold = Time.time + 2f;
                Plugin.Log.LogInfo($"Magnetic boots: the body was pushed {pushed / scale:0.0} m/s off what the boots set, standing on '{surface.name}'");
            }
            // The surface under the feet again; followed, smoothly, while it turns no more than Follow and is no more
            // than a step up or down.
            var found = Under(player, eye, surfaceNormal, scale, out var under);
            // Not found under the head (over an edge): the place held goes with the floor, as on a drifting girder.
            if (!found && surfaceBody != null) surfacePoint += surfaceBody.GetPointVelocity(surfacePoint) * Time.fixedDeltaTime;
            // Only the head over an edge (leaning out to look down or reach): the feet still stand where the boots hold
            // them, so the floor is not gone (review of ea6b897).
            if (FloorGone(found || StillStands(player, scale), surface != null && surface.enabled && surface.gameObject.activeInHierarchy, ref lostSince, Time.time))
            {
                Detach(KeepsLevel && surfaceBody != null && !surfaceBody.isKinematic ? "keep level: the floor can move" : "nothing under the feet");
                return;
            }
            if (found && Vector3.Angle(under.normal, surfaceNormal) <= Follow)
            {
                var jump = Vector3.Dot(under.point - surfacePoint, surfaceNormal);
                if (Mathf.Abs(jump) <= StepHeight * scale)
                {
                    var share = 1f - Mathf.Exp(-Time.fixedDeltaTime / SurfaceTime);
                    var off = Vector3.Angle(surfaceNormal, under.normal);
                    // A short slant with the surface level again behind it is a step: its height is followed, the body
                    // does not turn for it.
                    overStep = off > BendFrom && OnlyAStep(player, under, scale, off);
                    if (!overStep) surfaceNormal = Vector3.RotateTowards(surfaceNormal, under.normal, TurnStep(off, Time.fixedDeltaTime) * Mathf.Deg2Rad, 0f).normalized;
                    surfacePoint = under.point - surfaceNormal * (jump * (1f - share));
                    if (under.collider != surface) SetSurface(under.collider, under.rigidbody);
                    higherSince = -1f;
                }
                // A floor more than a step higher under the head (walked onto for real, lifted onto): taken after a
                // moment. A lower one is not: that is an edge, and taking it pulled the body down beside it.
                else if (jump > 0f && jump < 0.6f * standHeight)
                {
                    if (higherSince < 0f) higherSince = Time.time;
                    else if (Time.time - higherSince > AdoptAfter) Reseat(under, "a higher floor under the feet");
                }
                else higherSince = -1f;
            }
            else higherSince = -1f;
            // Where the head would be standing tall: that point is held at standing height, so a real crouch stays one,
            // all the way down: the body never gives way upwards (the model bends instead, BendFor).
            // The body goes down a little more than the head, so the real floor is the game's (Lowered).
            // In a real jump the body goes up with the head (jumpLift).
            var held = Lowered(crouch, standHeight, RealEyes(scale)) - jumpLift;
            Walk(player, eye + surfaceNormal * held, scale, Time.fixedDeltaTime);
            var ground = surfaceBody != null ? surfaceBody.GetPointVelocity(surfacePoint) : Vector3.zero;
            var height = Vector3.Dot(eye - surfacePoint, surfaceNormal);
            var pull = Mathf.Clamp((standHeight - held - height) / HoldTime, -MostPull * scale, MostPull * scale);
            lastSet = ground + surfaceNormal * pull + walk;
            player.velocity = lastSet;
        }

        // Whether the boots let go: nothing found under the feet for LostAfter seconds, or what they stood on is gone.
        // A gap walked over for a moment keeps them.
        internal static bool FloorGone(bool found, bool surfaceThere, ref float since, float now)
        {
            if (!surfaceThere) return true;
            if (found) { since = -1f; return false; }
            if (since < 0f) since = now;
            return now - since > LostAfter;
        }

        // The surface under the feet taken as it is found, at once, the feet set down on it anew.
        private static void Reseat(RaycastHit hit, string why)
        {
            var jump = Vector3.Dot(hit.point - surfacePoint, surfaceNormal);
            surfaceNormal = hit.normal;
            surfacePoint = hit.point;
            SetSurface(hit.collider, hit.rigidbody);
            FootAt[0].Placed = FootAt[1].Placed = false;
            FootAt[0].Stepping = FootAt[1].Stepping = false;
            higherSince = -1f;
            lostSince = -1f;
            if (logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: the surface taken anew ({why}): '{hit.collider.name}', {jump / VrCamera.WorldScale * 100f:0} cm {(jump >= 0f ? "above" : "below")} the one before");
        }

        // The surface stood on. The feet are kept in the space of what carries it (its rigidbody: the ship's plates are
        // colliders of their own on one body), and taken over when that changes.
        private static void SetSurface(Collider collider, Rigidbody body)
        {
            surface = collider;
            surfaceBody = body;
            var carrier = body != null ? body.transform : collider.transform;
            if (carrier == frame) return;
            var old = frame;
            var lost = !ReferenceEquals(old, null) && old == null;
            for (var i = 0; i < 2; i++)
            {
                ref var foot = ref FootAt[i];
                if (!foot.Placed) continue;
                if (lost)
                {
                    foot.Placed = foot.Stepping = false;
                    continue;
                }
                var at = World(foot.Local);
                var from = World(foot.FromLocal);
                frame = carrier;
                foot.Local = Local(at);
                foot.FromLocal = Local(from);
                frame = old;
            }
            frame = carrier;
        }

        // How far down the crouch is, 0 standing to 1: by how far the model's hips are below where they stand (hipsDown),
        // not by the head. Until 2026-12-11 it went by the head, as the knee going down did: bending forward, the head
        // down and the hips up, counted as crouching, so the walk slowed, the steps got slow and low, the knees turned
        // out, and the feet no longer stayed below the hips of a body bent over (FeetStay). Raik that day: "see whether
        // anything hangs on the head that should hang on the hips". Without the hips known, by the head as before.
        private static float Crouched => hipsDownKnown && Attached ? CrouchedBy(hipsDown / VrCamera.WorldScale) : Mathf.Clamp01(crouch / (CrouchFull * VrCamera.WorldScale));

        // The crouch from 0 to 1 by how far the hips are down, in meters: full at CrouchFullHips, which is how far the
        // hips are down with the head CrouchFull down and the body upright (the body goes down more than the head,
        // Lowered).
        internal static float CrouchedBy(float hipsDown) => Mathf.Clamp01(hipsDown / CrouchFullHips);

        // The left stick walks: along where the head looks, flattened onto the surface; up to speed and down again over
        // half a second or so, slower crouched.
        private static void Walk(Rigidbody player, Vector3 standing, float scale, float dt)
        {
            var cam = LynxCameraController.MainCameraTransform;
            var forward = cam != null ? Vector3.ProjectOnPlane(cam.forward, surfaceNormal) : Vector3.zero;
            if (forward.sqrMagnitude < 0.04f && cam != null) forward = Vector3.ProjectOnPlane(cam.up, surfaceNormal);
            var before = wanted;
            wanted = Vector3.zero;
            if (forward.sqrMagnitude > 1e-6f && VrInput.Left.Valid)
            {
                forward.Normalize();
                var right = Vector3.Cross(surfaceNormal, forward);
                var most = VrSettings.WalkSpeed.Value * Mathf.Lerp(Mathf.Lerp(1f, CrouchedSpeed, Crouched), KneelSpeed, kneel) * scale;
                wanted = WalkWanted(VrInput.Left.Stick, forward, right, most, StickDeadzone);
                // Sideways as the feet stand, in short steps: slower.
                var across = Vector3.Cross(surfaceNormal, feetForward);
                if (feetKnown && across.sqrMagnitude > 1e-6f) wanted = SlowedSideways(wanted, across.normalized, SideSpeed);
            }
            // Pushed from a stand: the first step goes at once (Plant), the body after it.
            if (wanted.sqrMagnitude > 1e-6f && before.sqrMagnitude <= 1e-6f && walk.magnitude < 0.15f * scale) starting = true;
            // Turned round while walking (Raik's log of 2026-12-13: walking backwards a foot stood 59 cm behind its
            // hip, the hips 23 cm down for it; it had been the foot ahead before the stick went the other way, and
            // waited for the other's whole swing): as from a stand, and a foot in the air comes down quickly.
            if (TurnsRound(before, wanted))
            {
                starting = true;
                for (var i = 0; i < 2; i++)
                {
                    ref var foot = ref FootAt[i];
                    if (foot.Stepping && foot.T < 1f) foot.Swing = Mathf.Min(foot.Swing, HurryLanding / (1f - foot.T));
                }
            }
            if (wanted.sqrMagnitude <= 1e-6f) starting = false;
            var rate = WalkRate(walk, wanted) * scale * dt;
            walk = Vector3.MoveTowards(walk, wanted, rate);
            walk = Vector3.ProjectOnPlane(walk, surfaceNormal);
            if (walk.sqrMagnitude < 1e-6f) return;
            // An edge ahead: no surface under where the feet would go.
            var ahead = standing + walk.normalized * (AheadForEdge * scale);
            var found = Nearest(player, ahead, -surfaceNormal, standHeight + LookFurther * scale, out var hit);
            if (found && Fixed(hit.rigidbody)
                && Vector3.Angle(hit.normal, surfaceNormal) <= Follow
                && Mathf.Abs(Vector3.Dot(standing - hit.point, surfaceNormal) - standHeight) <= StepHeight * scale + SlopeRise(Vector3.Angle(hit.normal, surfaceNormal), AheadForEdge * scale))
            {
                edgeTold = false;
                return;
            }
            walk = Vector3.zero;
            starting = false;
            if (!edgeTold)
            {
                edgeTold = true;
                VrInput.Left.Buzz(0.3f, 0.05f);
                if (logs++ < 200)
                {
                    // What makes it an edge, and whether the body itself stands off the surface held.
                    var why = !found ? $"nothing under the spot {AheadForEdge * 100f:0} cm ahead"
                        : !Fixed(hit.rigidbody) ? $"'{hit.collider.name}' there is loose"
                        : Vector3.Angle(hit.normal, surfaceNormal) > Follow ? $"'{hit.collider.name}' there slants {Vector3.Angle(hit.normal, surfaceNormal):0}°"
                        : $"'{hit.collider.name}' there lies {Vector3.Dot(hit.point - surfacePoint, surfaceNormal) / scale * 100f:0} cm from the plane stood on (up is positive; a step is up to {StepHeight * 100f:0})";
                    var bodyOff = (Vector3.Dot(standing - surfacePoint, surfaceNormal) - standHeight) / scale * 100f;
                    var underText = Under(player, standing, surfaceNormal, scale, out var underNow)
                        ? $"'{underNow.collider.name}' under the body, {Vector3.Dot(underNow.point - surfacePoint, surfaceNormal) / scale * 100f:0} cm from that plane" : "nothing under the body";
                    Plugin.Log.LogInfo($"Magnetic boots: an edge ahead, the walk stops there: {why}; standing on '{(surface != null ? surface.name : "nothing")}', the body {bodyOff:0} cm off standing height, {underText}");
                }
            }
        }

        // For the log: how far the surface the rays hit lies from what is drawn there, along its normal.
        private static string SeenAgainst(RaycastHit hit)
        {
            var drawn = hit.collider.GetComponentInParent<Renderer>();
            if (drawn == null) return "nothing drawn on that collider";
            var b = drawn.bounds;
            var n = hit.normal;
            var top = Vector3.Dot(b.center - hit.point, n) + Mathf.Abs(b.extents.x * n.x) + Mathf.Abs(b.extents.y * n.y) + Mathf.Abs(b.extents.z * n.z);
            return $"drawn by '{drawn.name}', whose box reaches {top * 100f:0} cm above the hit along its normal";
        }

        private static bool Seek(Rigidbody player, Vector3 head, Vector3 up, float scale, float reach, out RaycastHit best, out float bestSole)
        {
            best = default;
            bestSole = 0f;
            var found = false;
            var bestScore = float.MinValue;
            var down = -up;
            var side = Vector3.Cross(up, Mathf.Abs(Vector3.Dot(up, Vector3.forward)) < 0.9f ? Vector3.forward : Vector3.right).normalized;
            var sole = head + down * standHeight;
            var length = standHeight + LookFurther * scale;
            foreach (var tilt in Cone)
            {
                var count = tilt <= 0f ? 1 : Around;
                for (var i = 0; i < count; i++)
                {
                    var around = Quaternion.AngleAxis(360f * i / count, up) * side;
                    var dir = Quaternion.AngleAxis(tilt, around) * down;
                    if (!Nearest(player, head, dir, length / Mathf.Cos(tilt * Mathf.Deg2Rad), out var hit)) continue;
                    if (!Faces(hit.normal, up) || !Fixed(hit.rigidbody)) continue;
                    var distance = Vector3.Dot(sole - hit.point, hit.normal);
                    if (distance > reach || distance < -DeepestHold * standHeight) continue;
                    var score = Score(hit.normal, up, distance, reach);
                    if (score <= bestScore) continue;
                    if (tilt > 0f && (!Nearest(player, head, -hit.normal, length / Mathf.Cos(tilt * Mathf.Deg2Rad), out var below)
                        || !UnderTheBody(Vector3.Dot(below.point - hit.point, hit.normal) / scale)))
                    {
                        if (Time.time >= nextTold && logs++ < 200)
                        {
                            nextTold = Time.time + 2f;
                            Plugin.Log.LogInfo($"Magnetic boots: '{hit.collider.name}' beside the body not taken, it does not lie under it ({(below.collider != null ? $"'{below.collider.name}' there, {Vector3.Dot(below.point - hit.point, hit.normal) / scale * 100f:0} cm off its plane" : "nothing there")})");
                        }
                        continue;
                    }
                    bestScore = score;
                    best = hit;
                    bestSole = distance / scale;
                    found = true;
                }
            }
            return found;
        }

        // Whether the slanted surface under the feet is only a step: further the way walked (the last way, standing)
        // the surface lies as the one stood on again. Without a way known, as decided before.
        private static bool OnlyAStep(Rigidbody player, RaycastHit under, float scale, float off)
        {
            var way = walk.sqrMagnitude > 1e-6f ? walk : wanted.sqrMagnitude > 1e-6f ? wanted : lastWay;
            way = Vector3.ProjectOnPlane(way, surfaceNormal);
            if (way.sqrMagnitude < 1e-6f) return overStep;
            way.Normalize();
            lastWay = way;
            var lift = (StepOver + 0.1f) * scale;
            foreach (var further in StepLook)
            {
                if (!Nearest(player, under.point + way * (further * scale) + surfaceNormal * lift, -surfaceNormal, 2f * lift, out var hit) || !Fixed(hit.rigidbody)) continue;
                var height = Vector3.Dot(hit.point - surfacePoint, surfaceNormal);
                if (!LevelAgain(Vector3.Angle(hit.normal, surfaceNormal), height, StepOver * scale)) continue;
                if (!overStep && StepTold())
                    Plugin.Log.LogInfo($"Magnetic boots: a slant of {off:0}° under the feet ('{under.collider.name}') taken as a step: level again {further * 100f:0} cm on, {Mathf.Abs(height) / scale * 100f:0} cm {(height >= 0f ? "up" : "down")}");
                return true;
            }
            if (overStep && StepTold()) Plugin.Log.LogInfo($"Magnetic boots: a slant of {off:0}° under the feet ('{under.collider.name}') goes on: turning to it");
            return false;
        }

        // Steps are told at most once a second.
        private static bool StepTold()
        {
            if (Time.time < stepToldNext || logs >= 200) return false;
            stepToldNext = Time.time + 1f;
            logs++;
            return true;
        }

        private static bool Under(Rigidbody player, Vector3 head, Vector3 normal, float scale, out RaycastHit hit) =>
            Nearest(player, head, -normal, standHeight + LookFurther * scale, out hit) && Fixed(hit.rigidbody);

        // A hand of the climbing holds on to something fixed (a wall, or a part too heavy to carry).
        private static bool HoldsFirm(VrInput.Hand input) => VrClimb.TryGetHold(input, out _) && Fixed(VrClimb.HeldBody(input));

        // Something firm still under the place the boots hold, looked for from a little above it.
        private static bool StillStands(Rigidbody player, float scale) =>
            Nearest(player, surfacePoint + surfaceNormal * (StandCheck * scale), -surfaceNormal, 2f * StandCheck * scale, out var hit) && Fixed(hit.rigidbody);
        private const float StandCheck = 0.25f;

        // What the boots stand on: no body or a kinematic one (the whole ship shares one, NOTES "Impacts"), or a part of
        // FixedMass and more. With Keep level on only the first: a part cut free can move, and whoever keeps level is
        // let go to float level rather than be turned with it (Raik, 2026-12-19: "if keep level is on, someone is more
        // sensitive; standing on a part he cuts free, the boots let go, so that he floats, kept level").
        private static bool Fixed(Rigidbody body) => Holds(body != null, body != null && body.isKinematic, body != null ? body.mass : 0f, KeepsLevel);
        internal static bool Holds(bool hasBody, bool kinematic, float mass, bool keepLevel) =>
            !hasBody || kinematic || (!keepLevel && mass >= FixedMass);
        private static bool KeepsLevel => VrSettings.Stabilized != null && VrSettings.Stabilized.Value;

        // The nearest hit along a ray that is not the player, a loose tool, what a hand holds or a trigger.
        private static bool Nearest(Rigidbody player, Vector3 from, Vector3 dir, float length, out RaycastHit nearest)
        {
            nearest = default;
            var count = Physics.RaycastNonAlloc(from, dir, Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = float.MaxValue;
            var root = player != null ? player.transform.root : null;
            // What the hands hold is carried, not stood on nor an edge (review of 0.35.0: a part carried before the chest
            // stopped the walk as a loose edge ahead). Loose parts lying about stay what they are.
            var left = VrClimb.HeldBody(VrInput.Left);
            var right = VrClimb.HeldBody(VrInput.Right);
            for (var i = 0; i < count; i++)
            {
                var collider = Hits[i].collider;
                if (collider == null || (root != null && collider.transform.root == root) || VrLooseTools.Owns(collider)) continue;
                var body = collider.attachedRigidbody;
                if (body != null && (body == left || body == right)) continue;
                if (Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                nearest = Hits[i];
            }
            return best < float.MaxValue;
        }

        // From VrBody: held to a surface, the body (the playspace) turns its up to the surface's, smoothly.
        public static Quaternion Align(Quaternion playspace, float dt)
        {
            if (!Attached) return playspace;
            var up = playspace * Vector3.up;
            var turn = Quaternion.FromToRotation(up, surfaceNormal);
            return Quaternion.Slerp(Quaternion.identity, turn, 1f - Mathf.Exp(-dt / AlignTime)) * playspace;
        }

        // From VrFrame, after the torso: the legs, hanging straight, standing, stepping or crouched; and the standing
        // height from them.
        public static void LateUpdate()
        {
            var dt = Time.deltaTime;
            legs = Mathf.MoveTowards(legs, On && VrXr.IsRunning ? 1f : 0f, dt / LegsTime);
            var vr = VrCamera.Instance;
            if (legs <= 0f || vr == null || !Find())
            {
                feetKnown = false;
                PelvisTurn = 0f;
                return;
            }
            var cam = LynxCameraController.MainCameraTransform;
            var up = Attached ? surfaceNormal : vr.Playspace * Vector3.up;
            Turn(vr, up, cam, dt);
            VrSuitLocal.UpdateJoints();
            var scale = VrCamera.WorldScale;
            Measure(vr, up, cam, scale, dt);
            hipsDownKnown = false;
            if (Attached && heightKnown && Joint(Upper[0], out _, out var hipLeft) && Joint(Upper[1], out _, out var hipRight))
            {
                hipsDown = Mathf.Max(legLength * Straight + soleWorld - (Vector3.Dot((hipLeft + hipRight) * 0.5f - surfacePoint, up) + sag), 0f);
                hipsDownKnown = true;
            }
            var moving = Attached && (wanted.sqrMagnitude > 1e-6f || walk.magnitude > 0.05f * scale);
            if (wasMoving && !moving) stoppedAt = Time.time;
            wasMoving = moving;
            // The sag for the speed asked for, so the first stride already has its reach.
            var pace = Mathf.Max(walk.magnitude, wanted.magnitude) / scale;
            var hipsUp = (legLength * Straight - (hipsDownKnown ? hipsDown : 0f)) / scale;
            var ballNow = (BallOf[0] > 0f ? BallOf[0] : BallGuess * scale) / scale;
            // The hips bob with the step instead of staying down: as deep as the stride needs, all of it while both feet
            // stand, none with a foot half way through the air.
            var depth = moving ? BobDepth(pace, legLength / scale, hipsUp, soleWorld / scale, ballNow, StrikeReach(pace)) * scale : 0f;
            bobDepth = Attached ? Mathf.MoveTowards(bobDepth, depth, BobEase * scale * dt) : 0f;
            var swinging = FootAt[0].Stepping ? FootAt[0].T : FootAt[1].Stepping ? FootAt[1].T : -1f;
            var sagFor = bobDepth * Bob(swinging) + (moving ? WalkSag(pace, legLength / scale, hipsUp - bobDepth / scale, soleWorld / scale, ballNow) * scale : 0f);
            // And never less than the legs need to reach both feet where they stand: quickly down, slowly up.
            var reach = Attached ? Mathf.Min(Mathf.Max(HipsDownFor(0, up), HipsDownFor(1, up)), MostReachSag * scale) : 0f;
            reachedBy = Mathf.Max(reachedBy, reach);
            // For the log: how often and how far the hips dipped below the walking sag while walking.
            if (moving && reach > sagFor + 0.01f * scale)
            {
                if (!dipping) dips++;
                dipping = true;
                if (reach - sagFor > dipMost)
                {
                    dipMost = reach - sagFor;
                    dipFoot = HipsDownFor(0, up) >= HipsDownFor(1, up) ? 0 : 1;
                    var way = wanted.sqrMagnitude > 1e-6f ? wanted.normalized : walk.sqrMagnitude > 1e-8f ? walk.normalized : feetForward;
                    if (Joint(Upper[dipFoot], out _, out var dipHip))
                    {
                        var stands = World(FootAt[dipFoot].Local);
                        var off = Vector3.ProjectOnPlane(dipHip - stands, up);
                        dipBehind = Vector3.Dot(off, way);
                        dipAside = (off - way * dipBehind).magnitude;
                        dipBelow = -Vector3.Dot(stands - surfacePoint, up);
                        dipToeward = Toeward(way, feetForward);
                    }
                }
            }
            else dipping = false;
            if (!Attached) sag = 0f;
            else if (reach > sag && reach > sagFor) sag = Mathf.MoveTowards(sag, reach, ReachSagSpeed * scale * dt);
            else sag = Mathf.MoveTowards(sag, Mathf.Max(sagFor, reach), BobRate * scale * dt);
            Kneel(scale, dt);
            for (var i = 0; i < 2; i++)
            {
                if (Attached)
                {
                    // Kneeling, the knee's foot is kept below its hip and the set-up leg stands where its pose puts
                    // it (Leg): neither steps.
                    if (kneeDown >= 0 && kneel > 0.5f)
                    {
                        if (i == kneeDown) KeepBelowHip(i, up, scale);
                    }
                    else Plant(i, up, scale, dt, moving);
                }
                Leg(i, up, scale);
            }
            // The pelvis turns with the step, for VrTorso's next frame: by where the feet are now, also in the air.
            var pelvisFor = 0f;
            if (Attached && feetKnown && kneeDown < 0 && FootAt[0].Placed && FootAt[1].Placed && scale > 1e-4f)
                pelvisFor = PelvisFor(Vector3.Dot(SoleAt(1, up) - SoleAt(0, up), feetForward) / scale);
            PelvisTurn = Mathf.MoveTowards(PelvisTurn, pelvisFor, PelvisRate * dt);
            if (Attached && Time.unscaledTime >= nextLog && logs < 200)
            {
                nextLog = Time.unscaledTime + 10f;
                logs++;
                Plugin.Log.LogInfo($"Magnetic boots: standing height {standHeight / scale:0.00}, the head {crouch / scale * 100f:0} cm below standing tall (the body {Lowered(crouch, standHeight, RealEyes(scale)) / scale * 100f:0}, the real eyes {RealEyes(scale) / scale:0.00} above the floor {(FloorKnown ? "as tracked" : "by the height set")}; the legs take {MostCrouch(legLength, MinHip * scale) / scale * 100f:0}, the hips {(hipsDownKnown ? (hipsDown / scale * 100f).ToString("0") : "-")} cm down), walking {walk.magnitude / scale:0.00} of {wanted.magnitude / scale:0.00} m/s, feet {Vector3.Distance(World(FootAt[0].Local), World(FootAt[1].Local)) / scale * 100f:0} cm apart; tracked heights: head {vr.transform.localPosition.y:0.00} (standing tall {standY:0.00}), {TrackedHands()}; since the last line a leg fell at most {fellShort / scale * 100f:0.0} cm short of its foot and the hips came down {reachedBy / scale * 100f:0.0} cm for the legs to reach; walking they dipped {dips} times, at most {dipMost / scale * 100f:0.0} cm{(dips > 0 ? $" (then the {(dipFoot == 0 ? "left" : "right")} foot stood {dipBehind / scale * 100f:0} cm behind its hip the way walked, {dipAside / scale * 100f:0} cm aside and {dipBelow / scale * 100f:0} cm below the surface followed, walking {(dipToeward > 0.5f ? "forwards" : dipToeward < -0.5f ? "backwards" : "sideways")})" : "")}; {landings} feet landed, on average {(landings > 0 ? landedAhead / landings / scale * 100f : 0f):0} cm ahead of their hip, {liftings} lifted, on average {(liftings > 0 ? liftedBehind / liftings / scale * 100f : 0f):0} cm behind it; the pelvis turned {PelvisTurn:0.0}°");
                fellShort = reachedBy = dipMost = landedAhead = liftedBehind = 0f;
                dips = landings = liftings = 0;
            }
        }

        // A knee goes down once the hips are low enough for it to reach the floor, and stays down a little higher.
        internal static bool KneeGoesDown(float hipHeight, float thigh, float kneeLift, float band, bool isDown) =>
            hipHeight < thigh + kneeLift + (isDown ? band : -band);

        // The second crouch stage: once the body is low enough for a knee to reach the floor, the knee on the side of
        // the lower hand (the arm reaching down) goes down, over KneelTime, and comes up again a little higher than it
        // went down.
        private static void Kneel(float scale, float dt)
        {
            var down = false;
            if (Attached && heightKnown && thighLength > 0f)
            {
                // By how high the model's hips are, not by how far the head is down: bending forward takes the head down
                // and leaves the hips up (Raik, 2026-12-11: "bending forward or kneeling down a little, the first knee
                // folds all the way, too early; my hips have to be a good deal lower for that to make sense").
                var held = Lowered(crouch, standHeight, RealEyes(scale));
                var hipHeight = legLength * Straight + soleWorld - held;
                if (Joint(Upper[0], out _, out var hipLeft) && Joint(Upper[1], out _, out var hipRight))
                    hipHeight = Vector3.Dot((hipLeft + hipRight) * 0.5f - surfacePoint, surfaceNormal);
                down = KneeGoesDown(hipHeight, thighLength, KneeLift * scale, KneelBand * scale, kneeDown >= 0);
                if (down && kneeDown < 0)
                {
                    kneeDown = LowerHand();
                    if (logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: down on the {(kneeDown == 0 ? "left" : "right")} knee, the hips {hipHeight / scale * 100f:0} cm above the surface (a knee reaches it from {(thighLength + KneeLift * scale) / scale * 100f:0}), the body {held / scale * 100f:0} cm below standing");
                }
            }
            kneel = Mathf.MoveTowards(kneel, down ? 1f : 0f, dt / KneelTime);
            reachingDown = Mathf.MoveTowards(reachingDown, LowerHandHeight(out var lowerHand) ? ReachingDown(lowerHand) : 1f, dt / ReachTime);
            if (!down && kneel <= 0f) kneeDown = -1;
            if (kneeDown < 0 || !Attached) shufflePlaced = shuffling = false;
        }

        // The lower hand's height above the real floor, in meters; false without a tracked floor or hand.
        private static bool LowerHandHeight(out float height)
        {
            height = 0f;
            if (!VrXr.FloorTracked) return false;
            var leftAt = Vector3.zero;
            var rightAt = Vector3.zero;
            var left = VrInput.Left.Tracked && VrInput.Left.TryGetPosition(out leftAt);
            var right = VrInput.Right.Tracked && VrInput.Right.TryGetPosition(out rightAt);
            if (!left && !right) return false;
            height = left && right ? Mathf.Min(leftAt.y, rightAt.y) : left ? leftAt.y : rightAt.y;
            return true;
        }

        // The side of the lower hand: 0 left, 1 right; the foot that stepped last without hands.
        private static int LowerHand()
        {
            var leftAt = Vector3.zero;
            var rightAt = Vector3.zero;
            var left = VrInput.Left.Tracked && VrInput.Left.TryGetPosition(out leftAt);
            var right = VrInput.Right.Tracked && VrInput.Right.TryGetPosition(out rightAt);
            if (left && right) return leftAt.y < rightAt.y ? 0 : 1;
            return left ? 0 : right ? 1 : lastFoot;
        }

        // The kneeling leg's foot is kept below its hip, to stand there again when the knee comes up.
        private static void KeepBelowHip(int i, Vector3 up, float scale)
        {
            ref var foot = ref FootAt[i];
            foot.Placed = true;
            foot.Stepping = false;
            foot.Local = Local(Home(i, up, scale));
            foot.Forward = Pointing(i, up);
            foot.Up = up;
        }

        // How far the hips have to come down for this leg to reach its planted foot (0 while it steps or is not set).
        private static float HipsDownFor(int i, Vector3 up)
        {
            ref var foot = ref FootAt[i];
            if (kneeDown >= 0 && kneel > 0f) return 0f;
            if (!foot.Placed || foot.Stepping || !Joint(Upper[i], out _, out var hip)) return 0f;
            // Just landed on its heel, its ankle is back by the toes' lift until it has rolled flat: not out of reach.
            if (foot.Strike > 0f && Time.time - foot.Landed < StrikeRoll) return 0f;
            // The hips as they are without the sag they have now.
            var from = hip + up * sag - (World(foot.Local) + up * (soleWorld + jumpLift));
            var height = Vector3.Dot(from, up);
            var down = ReachSag(height, (from - up * height).magnitude, legLength * ReachStraight);
            // Left behind the hip it comes onto its ball first (HeelFor): only what that leaves takes the hips down.
            var along = Vector3.ProjectOnPlane(foot.Forward, up);
            if (down > 0f && along.sqrMagnitude > 1e-6f && Vector3.Dot(from, along) > 0f)
            {
                var ball = BallOf[i] > 0f ? BallOf[i] : BallGuess * VrCamera.WorldScale;
                HeelAnkle(MostWalkHeel, soleWorld, ball, out var back, out var lifted);
                var onBall = from - along.normalized * (ball - back) - up * (lifted - soleWorld);
                var high = Vector3.Dot(onBall, up);
                down = Mathf.Min(down, ReachSag(high, (onBall - up * high).magnitude, legLength * ReachStraight));
            }
            return down;
        }

        // The legs' length and the standing height: the tracked head above the hips while standing tall, the hips above
        // the soles with the legs straight.
        private static void Measure(VrCamera vr, Vector3 up, Transform cam, float scale, float dt)
        {
            if (!Joint(Upper[0], out var hipRest, out var hipLeft) || !Joint(Upper[1], out _, out var hipRight)) return;
            if (!Joint(Lower[0], out var kneeRest, out _) || !Joint(Feet[0], out var ankleRest, out _)) return;
            var unit = MeshToWorld(Upper[0]);
            legLength = (Vector3.Distance(hipRest, kneeRest) + Vector3.Distance(kneeRest, ankleRest)) * unit;
            thighLength = Vector3.Distance(hipRest, kneeRest) * unit;
            if (crouch > 0.03f * scale || walk.sqrMagnitude > 1e-6f) return;
            if (!VrToolModels.TrackingToWorld(vr.transform.localPosition, vr.HeadRotation, out var eye, out _))
            {
                if (cam == null) return;
                eye = cam.position;
            }
            // The hips where they are without the sag (they come down for the legs to reach, HipsDownFor).
            var head = Vector3.Dot(eye - (hipLeft + hipRight) * 0.5f, up) - sag;
            var sole = Sole(unit);
            var height = head + legLength * Straight + sole;
            if (height < 0.8f * scale || height > 2.6f * scale) return;
            if (!heightKnown && logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: standing height {height / scale:0.00} (the tracked head {head / scale:0.00} above the hips, legs {legLength / scale:0.00}, soles {sole / scale * 100f:0} cm)");
            standHeight = heightKnown ? Mathf.Lerp(standHeight, height, 1f - Mathf.Exp(-dt * 2f)) : height;
            heightKnown = true;
        }

        // The feet's heading: where the body faces (VrTorso, which takes its time and a dead zone itself), followed only
        // once it is FeetTurnFrom away or while walking, then at FeetTurnSpeed.
        private static void Turn(VrCamera vr, Vector3 up, Transform cam, float dt)
        {
            var body = VrTorso.Upright ? vr.Playspace * Quaternion.AngleAxis(VrTorso.Heading, Vector3.up) * Vector3.forward
                : cam != null ? cam.forward : vr.Playspace * Vector3.forward;
            body = Vector3.ProjectOnPlane(body, up);
            if (body.sqrMagnitude < 1e-4f && cam != null) body = Vector3.ProjectOnPlane(-cam.up, up);
            if (body.sqrMagnitude < 1e-6f) return;
            body.Normalize();
            if (!feetKnown)
            {
                feetForward = body;
                feetKnown = true;
                return;
            }
            feetForward = Vector3.ProjectOnPlane(feetForward, up);
            if (feetForward.sqrMagnitude < 1e-6f) feetForward = body;
            feetForward.Normalize();
            var off = Vector3.Angle(feetForward, body);
            if (off > FeetTurnFrom || (Walking && off > 5f) || turningFeet)
            {
                turningFeet = off > 2f;
                feetForward = Vector3.RotateTowards(feetForward, body, FeetTurnSpeed * Mathf.Deg2Rad * dt, 0f);
            }
        }

        // Where a foot points: the feet's heading, the toes a little outwards.
        private static Vector3 Pointing(int i, Vector3 up) => Quaternion.AngleAxis(i == 0 ? -ToeOut : ToeOut, up) * feetForward;

        private static Vector3 World(Vector3 local) => frame != null ? frame.TransformPoint(local) : local;
        private static Vector3 Local(Vector3 world) => frame != null ? frame.InverseTransformPoint(world) : world;
        private static Vector3 Flat(Vector3 point, Vector3 up) => point - up * Vector3.Dot(point - surfacePoint, up);

        // A planted foot stays. Walking, it lifts once it is half a stride behind its hip and lands half a stride ahead of
        // where the hip will be; standing, it steps once the body has moved well away from it, or closes up after a walk.
        private static void Plant(int i, Vector3 up, float scale, float dt, bool moving)
        {
            ref var foot = ref FootAt[i];
            var home = Home(i, up, scale);
            if (!foot.Placed)
            {
                foot.Placed = true;
                foot.Stepping = false;
                foot.Local = Local(OnSurface(home, up, scale, out foot.Up));
                foot.Forward = Pointing(i, up);
                return;
            }
            var speed = walk.magnitude;
            if (foot.Stepping)
            {
                foot.T += dt / foot.Swing;
                var remaining = Mathf.Max(1f - foot.T, 0f) * foot.Swing;
                // As far ahead as the hip goes on in half the stance after the landing, at the speed it has by the
                // middle of that: picking up speed, the foot is set down further ahead, the body comes after it.
                var landing = Vector3.MoveTowards(walk, wanted, WalkRate(walk, wanted) * scale * (remaining + 0.5f * HalfStance(foot.Swing)));
                foot.To = OnSurface(Apart(i, Landing(home, walk, remaining, Lead(landing, HalfStance(foot.Swing), Reaching(i, up, scale, foot.Toeward), Trailing(i, up, scale, foot.Toeward))), up, scale), up, scale, out foot.ToUp);
                foot.ToForward = Pointing(i, up);
                if (foot.T >= 1f)
                {
                    foot.Stepping = false;
                    foot.Local = Local(foot.To);
                    foot.Forward = foot.ToForward;
                    foot.Up = foot.ToUp;
                    stepEnded = Time.time;
                    foot.Landed = Time.time;
                    // On its heel only walking forwards.
                    foot.Strike = HeelStrike * Mathf.Clamp01(walk.magnitude / (0.5f * scale)) * Mathf.Clamp01(foot.Toeward);
                    VrBootSteps.Step(i, foot.To, walk.magnitude / scale);
                    if (walk.sqrMagnitude > 1e-8f)
                    {
                        landings++;
                        landedAhead += Vector3.Dot(Vector3.ProjectOnPlane(foot.To - home, up), walk.normalized);
                    }
                }
                return;
            }
            ref var other = ref FootAt[1 - i];
            if (other.Stepping || Time.time - stepEnded < StepRest) return;
            // Sideways the steps are short and quick.
            var going = wanted.sqrMagnitude > 1e-6f ? wanted : walk;
            var sideways = going.sqrMagnitude > 1e-8f ? Mathf.Abs(Vector3.Dot(going.normalized, Vector3.Cross(up, feetForward))) : 0f;
            // Forwards, backwards or sideways: what a leg reaches ahead and behind differs (AheadReach, BehindReach).
            var toeward = Toeward(Vector3.ProjectOnPlane(going, up), Vector3.ProjectOnPlane(feetForward, up));
            var ahead = Reaching(i, up, scale, toeward);
            var behind = Trailing(i, up, scale, toeward);
            // No longer in the air than the legs' reach allows at this speed (SwingFor): shorter, quicker steps
            // instead of the hips coming down.
            var swing = Mathf.Lerp(SwingFor(speed / scale, (ahead + behind) / scale), SideSwing, sideways) + 0.1f * Crouched;
            var firstStep = false;
            var offset = Vector3.ProjectOnPlane(World(foot.Local) - home, up);
            var otherOffset = other.Placed ? Vector3.ProjectOnPlane(World(other.Local) - Home(1 - i, up, scale), up) : Vector3.zero;
            float need, otherNeed;
            bool go;
            if (moving)
            {
                var way = (wanted.sqrMagnitude > 1e-6f ? wanted : walk).normalized;
                need = -Vector3.Dot(offset, way);
                otherNeed = -Vector3.Dot(otherOffset, way);
                // A foot lands as far ahead as a flat foot reaches and stays behind the longer for it, on its ball.
                var stride = speed * HalfStance(swing);
                var half = Mathf.Max(Mathf.Min(2f * stride - LeadFor(stride, ahead, behind), behind), MinHalfStride * scale);
                // Half a stride behind, or well off to the side (a foot ahead of its hip has just landed there).
                var aside = offset + way * need;
                go = need >= half * 0.85f || aside.magnitude > AsideWalking * scale;
                // A foot its leg no longer reaches, even on its ball, lifts at once (the hips would come down for it).
                if (!go && need > 0f && HipsDownFor(i, up) > sag + 0.02f * scale)
                {
                    go = true;
                    otherNeed = float.MinValue;
                }
                // The first step of a walk at once, with the foot on the side walked to (else the one that rested longer).
                if (!go && starting)
                {
                    var side = Vector3.Dot(way, Vector3.Cross(up, feetForward));
                    // Straight on, the foot further behind the way walked (turning round, the one that was ahead).
                    var further = need > otherNeed + 0.03f * scale ? i : otherNeed > need + 0.03f * scale ? 1 - i : 1 - lastFoot;
                    var first = side > 0.3f ? 1 : side < -0.3f ? 0 : further;
                    go = first == i;
                    if (go)
                    {
                        otherNeed = float.MinValue;
                        firstStep = true;
                    }
                }
            }
            else
            {
                need = offset.magnitude;
                otherNeed = otherOffset.magnitude;
                var closing = Time.time - stoppedAt < CloseFor;
                go = need > (closing ? CloseStep : StandStep(Crouched)) * scale;
                if (!closing)
                {
                    swing = Mathf.Min(swing, StandSwing + 0.1f * Crouched);
                    var leader = Leader(-Vector3.Dot(offset + otherOffset, Vector3.Cross(up, feetForward)) * 0.5f / scale);
                    if (leader == i) need += LeadFirst * scale;
                    else if (leader == 1 - i) otherNeed += LeadFirst * scale;
                }
            }
            if (Vector3.Angle(foot.Forward, Pointing(i, up)) > FeetTurnFrom * 0.8f) go = true;
            // The one further from where it should be goes first.
            if (!go || otherNeed > need + 0.02f * scale) return;
            starting = false;
            lastFoot = i;
            if (firstStep) swing = Mathf.Min(swing, StartSwing);
            else if (moving)
            {
                liftings++;
                liftedBehind += need;
            }
            foot.Stepping = true;
            foot.T = 0f;
            foot.Swing = swing;
            foot.Toeward = moving ? toeward : 1f;
            foot.Lift = StepLift * scale * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(speed / scale)) * Mathf.Lerp(1f, 0.6f, Crouched);
            foot.FromLocal = foot.Local;
            foot.FromForward = foot.Forward;
            foot.FromUp = foot.Up;
            var landingSpeed = Vector3.MoveTowards(walk, wanted, WalkRate(walk, wanted) * scale * (swing + 0.5f * HalfStance(swing)));
            foot.To = OnSurface(Apart(i, Landing(home, walk, swing, Lead(landingSpeed, HalfStance(swing), ahead, behind)), up, scale), up, scale, out foot.ToUp);
            foot.ToForward = Pointing(i, up);
        }

        // A landing place on this foot's own side of the other foot, where that stands or is about to.
        private static Vector3 Apart(int i, Vector3 to, Vector3 up, float scale)
        {
            ref var other = ref FootAt[1 - i];
            if (!other.Placed) return to;
            var right = Vector3.Cross(up, feetForward);
            if (right.sqrMagnitude < 1e-6f) return to;
            var at = other.Stepping ? other.To : World(other.Local);
            return KeptApart(to, at, right.normalized, i == 0 ? -1f : 1f, LeastApart * scale);
        }

        // How far ahead of its hip this foot reaches landing: the hips as high as they are at the step's two-footed
        // moment (down by the bob, whatever they are down now), the foot coming down on its heel.
        // `toeward`: how far the walk goes the way the feet point (AheadReach).
        private static float Reaching(int i, Vector3 up, float scale, float toeward)
        {
            Joint(Upper[i], out _, out var hip);
            var unit = MeshToWorld(Upper[i]);
            var height = Vector3.Dot(hip - surfacePoint, up) + sag - bobDepth - Sole(unit);
            return AheadReach(StrideReach(legLength, height), TrailReach(legLength, height, Sole(unit), BallOf[i] > 0f ? BallOf[i] : BallGuess * scale),
                StrikeReach(walk.magnitude / scale) * scale, toeward);
        }

        // How far behind its hip (against the way walked) this foot is left: on its ball walking forwards, else flat.
        private static float Trailing(int i, Vector3 up, float scale, float toeward)
        {
            Joint(Upper[i], out _, out var hip);
            var unit = MeshToWorld(Upper[i]);
            var height = Vector3.Dot(hip - surfacePoint, up) + sag - bobDepth - Sole(unit);
            return BehindReach(StrideReach(legLength, height), TrailReach(legLength, height, Sole(unit), BallOf[i] > 0f ? BallOf[i] : BallGuess * scale), toeward);
        }

        // Where a foot's sole is now: where it stands, or along its step.
        private static Vector3 SoleAt(int i, Vector3 up)
        {
            ref var foot = ref FootAt[i];
            return foot.Stepping ? StepPoint(World(foot.FromLocal), foot.To, up, foot.Lift, foot.T) : World(foot.Local);
        }

        // Where a foot stands at rest: below its hip, a little outwards, on the surface.
        private static Vector3 Home(int i, Vector3 up, float scale)
        {
            Joint(Upper[i], out _, out var hip);
            var right = Vector3.Cross(up, feetForward);
            // Below where the hip was before the body bent: bending takes the hips back, not the feet.
            return Flat(hip - HipsLeaned + right * ((i == 0 ? -FootOutward : FootOutward) * scale), up);
        }

        // A point moved onto the surface found under it, or onto the surface's plane.
        private static Vector3 OnSurface(Vector3 point, Vector3 up, float scale, out Vector3 normal)
        {
            if (Nearest(VrToolCollide.Player(), point + up * (0.45f * scale), -up, 0.9f * scale, out var hit) && Fixed(hit.rigidbody) && Vector3.Angle(hit.normal, up) <= Follow)
            {
                // On a step's slant the foot stands as the body does, not tipped onto it.
                normal = overStep && Vector3.Angle(hit.normal, up) > BendFrom ? up : hit.normal;
                return hit.point;
            }
            normal = up;
            return Flat(point, up);
        }

        // One leg, from its hip to its foot: flying, the foot straight below the hip; held, planted or stepping.
        private static void Leg(int i, Vector3 up, float scale)
        {
            if (Upper[i] == null || Lower[i] == null || Feet[i] == null) return;
            if (!Joint(Upper[i], out var hipRest, out var hip) || !Joint(Lower[i], out var kneeRest, out _) || !Joint(Feet[i], out var ankleRest, out _)) return;
            var unit = MeshToWorld(Upper[i]);
            var soleBelow = Sole(unit);
            soleWorld = soleBelow;
            Vector3 sole;
            Vector3 forward;
            var pitch = 0f;
            var toesUp = 0f;
            var footUp = up;
            ref var foot = ref FootAt[i];
            if (!Attached || !foot.Placed)
            {
                var right = Vector3.Cross(up, feetForward);
                sole = hip - HipsLeaned + right * ((i == 0 ? -FootOutward : FootOutward) * scale) - up * (legLength * Straight + soleBelow);
                forward = Pointing(i, up);
            }
            else if (foot.Stepping)
            {
                sole = StepPoint(World(foot.FromLocal), foot.To, up, foot.Lift, foot.T) + up * jumpLift;
                forward = Vector3.Slerp(foot.FromForward, foot.ToForward, Mathf.Clamp01(foot.T));
                footUp = Vector3.Slerp(Known(foot.FromUp, up), Known(foot.ToUp, up), Mathf.Clamp01(foot.T)).normalized;
                // The toes down as the foot leaves; up as it comes down, heel first (toesUp, about the heel).
                var walking = Mathf.Clamp01(walk.magnitude / (0.5f * scale));
                pitch = foot.T < 0.5f ? FootPitch * Mathf.Sin(Mathf.Clamp01(foot.T) * 2f * Mathf.PI) * walking : 0f;
                toesUp = ToesUp(foot.T) * walking * Mathf.Clamp01(foot.Toeward);
            }
            else
            {
                // Where it was set down, not on the plane followed: on a step or the plate before a bend it stays there.
                // In a real jump off the floor with the body, the toes down.
                sole = World(foot.Local) + up * jumpLift;
                forward = foot.Forward;
                footUp = Known(foot.Up, up);
                pitch = JumpToes * Mathf.Clamp01(jumpLift / (JumpToesBy * scale));
                // Just landed on its heel: rolling flat.
                if (foot.Strike > 0f && Time.time - foot.Landed < StrikeRoll && jumpLift <= 0f)
                    toesUp = foot.Strike * (1f - Mathf.SmoothStep(0f, 1f, (Time.time - foot.Landed) / StrikeRoll));
            }
            forward = Vector3.ProjectOnPlane(forward, up);
            if (forward.sqrMagnitude < 1e-6f) forward = feetForward;
            forward.Normalize();
            var across = Vector3.Cross(up, forward);
            var frame = Rest(up, forward);
            var thighRest = (kneeRest - hipRest) * unit;
            var shinRest = (ankleRest - kneeRest) * unit;
            // The foot flat on the surface it stands on, the ankle above its sole along that surface's up.
            var footForward = Vector3.ProjectOnPlane(forward, footUp);
            if (footForward.sqrMagnitude < 1e-6f) footForward = forward;
            footForward.Normalize();
            var ankle = sole + footUp * soleBelow;
            // Landing and just landed, the foot stands on its heel, the toes up: turned about where the heel touches.
            if (toesUp > 0f && Attached && kneeDown < 0)
            {
                var heelAt = sole - footForward * (HeelBack * scale);
                ankle = heelAt + Quaternion.AngleAxis(-toesUp, Vector3.Cross(footUp, footForward)) * (ankle - heelAt);
                pitch -= toesUp;
            }
            // Planted and left behind its hip, the foot rolls onto its ball, the heel up as far as the leg needs to
            // reach it, the toes flat: the hips stay up walking (Raik, 2026-12-11).
            var ballLength = BallGuess * scale;
            if (Toes[i] != null && Joint(Toes[i], out var toeAt, out _)) ballLength = Mathf.Max(Vector3.Dot(toeAt - ankleRest, meshFrame * Vector3.forward) * unit, 0.05f * scale);
            BallOf[i] = ballLength;
            var heelUp = 0f;
            if (Attached && foot.Placed && kneeDown < 0 && jumpLift <= 0f)
            {
                var ballAt = sole + footForward * ballLength;
                if (!foot.Stepping)
                {
                    var toHip = hip - ballAt;
                    var ahead = Vector3.Dot(toHip, footForward);
                    var height = Vector3.Dot(toHip, footUp);
                    heelUp = HeelFor(ahead, (toHip - footForward * ahead - footUp * height).magnitude, height, (thighRest.magnitude + shinRest.magnitude) * ReachStraight, soleBelow, ballLength, MostWalkHeel);
                    HeelWas[i] = heelUp;
                }
                // Lifting off, the heel comes down from where it was over the first part of the swing, not at once.
                else
                {
                    heelUp = HeelWas[i] * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(foot.T / HeelDownBy)));
                    // Walking backwards it comes down behind the body on its ball: the heel up, over the second half
                    // of the swing, as far as it will be standing there.
                    if (foot.Toeward < 0f && foot.T > 0.5f)
                    {
                        var toHip = hip - (foot.To + footForward * ballLength);
                        var ahead = Vector3.Dot(toHip, footForward);
                        var height = Vector3.Dot(toHip, footUp);
                        var landed = HeelFor(ahead, (toHip - footForward * ahead - footUp * height).magnitude, height, (thighRest.magnitude + shinRest.magnitude) * ReachStraight, soleBelow, ballLength, MostWalkHeel);
                        heelUp = Mathf.Max(heelUp, landed * Mathf.Clamp01(-foot.Toeward) * Mathf.SmoothStep(0f, 1f, (foot.T - 0.5f) * 2f));
                    }
                }
                if (heelUp > 0f) ankle = ballAt + Quaternion.AngleAxis(heelUp, Vector3.Cross(footUp, footForward)) * (ankle - ballAt);
            }
            else HeelWas[i] = 0f;
            // The knee towards where the foot points, a little outwards, more so crouched.
            var outward = Mathf.Lerp(KneeOut, KneeOutCrouched, Crouched);
            var toward = Quaternion.AngleAxis(i == 0 ? -outward : outward, up) * forward;
            var knee = Knee(hip, ankle, thighRest.magnitude, shinRest.magnitude, toward);
            var kneeling = Attached && i == kneeDown && kneel > 0f;
            if (Attached && foot.Placed && !foot.Stepping && !kneeling) fellShort = Mathf.Max(fellShort, Vector3.Distance(hip, ankle) - thighRest.magnitude - shinRest.magnitude);
            var thighTurn = Quaternion.FromToRotation(frame * thighRest, knee - hip) * frame;
            var shinTurn = Quaternion.FromToRotation(frame * shinRest, ankle - knee) * frame;
            var footFrame = Rest(footUp, footForward);
            if (pitch != 0f) footFrame = Quaternion.AngleAxis(pitch, Vector3.Cross(footUp, footForward)) * footFrame;
            var flatToes = footFrame;
            if (heelUp > 0f) footFrame = Quaternion.AngleAxis(heelUp, Vector3.Cross(footUp, footForward)) * footFrame;
            if (kneeling)
            {
                // The knee on the surface ahead of the hip, the shin lying back along it, the foot stretched back.
                var thigh = thighRest.magnitude;
                var shin = shinRest.magnitude;
                var lift = KneeLift * scale;
                var hipHeight = Vector3.Dot(hip - surfacePoint, up);
                var down = Mathf.Clamp(hipHeight - lift, 0f, thigh);
                var kneeAt = hip - up * down + forward * KneeAhead(hipHeight, thigh, lift);
                var rise = (KneelAnkleLift - KneeLift) * scale;
                var ankleAt = kneeAt + up * rise - forward * Mathf.Sqrt(Mathf.Max(shin * shin - rise * rise, 0f));
                var by = Mathf.SmoothStep(0f, 1f, kneel);
                thighTurn = Quaternion.Slerp(thighTurn, Quaternion.FromToRotation(frame * thighRest, kneeAt - hip) * frame, by);
                shinTurn = Quaternion.Slerp(shinTurn, Quaternion.FromToRotation(frame * shinRest, ankleAt - kneeAt) * frame, by);
                footFrame = Quaternion.Slerp(footFrame, Quaternion.AngleAxis(KneelFootPitch, across) * frame, by);
            }
            var toeFrame = heelUp > 0f ? flatToes : footFrame;
            if (Attached && kneeDown >= 0 && i != kneeDown && kneel > 0f)
            {
                // The other leg, set up: the thigh level and outwards, the shin leaning forward, the foot on its ball
                // with the heel lifted as far as that takes, the toes flat.
                var thigh = thighRest.magnitude;
                var shin = shinRest.magnitude;
                var ball = BallGuess * scale;
                if (Toes[i] != null && Joint(Toes[i], out var toeRest, out _)) ball = Mathf.Max(Vector3.Dot(toeRest - ankleRest, meshFrame * Vector3.forward) * unit, 0.05f * scale);
                var hipHeight = Vector3.Dot(hip - surfacePoint, up);
                SetUpLeg(hipHeight, thigh, shin, soleBelow, ball, out var rise, out var lean, out var heel);
                var ahead = Vector3.ProjectOnPlane(feetForward, up).normalized;
                var side = i == 0 ? -1f : 1f;
                var thighWay = Quaternion.AngleAxis(side * KneelOut, up) * ahead;
                var kneeAt = hip + (thighWay * Mathf.Cos(rise * Mathf.Deg2Rad) + up * Mathf.Sin(rise * Mathf.Deg2Rad)) * thigh;
                var ankleHeight = soleBelow * Mathf.Cos(heel * Mathf.Deg2Rad) + ball * Mathf.Sin(heel * Mathf.Deg2Rad);
                var kneeHeight = hipHeight + thigh * Mathf.Sin(rise * Mathf.Deg2Rad);
                var ankleAt = kneeAt - up * (kneeHeight - ankleHeight) - ahead * (shin * Mathf.Sin(lean * Mathf.Deg2Rad));
                // Moving, the foot does not slide along with the body: it stays and shuffles after its place in the
                // pose in small steps, the knee bent to wherever it stands.
                if (kneel > 0.5f && scale > 1e-4f)
                {
                    var place = Flat(ankleAt, up);
                    if (!shufflePlaced)
                    {
                        shufflePlaced = true;
                        shuffling = false;
                        shuffleLocal = Local(place);
                    }
                    var stands = World(shuffleLocal);
                    // Far off (the surface's space changed under it): there at once, no step across.
                    if (Vector3.Distance(stands, place) > 0.3f * scale)
                    {
                        shuffling = false;
                        shuffleLocal = Local(place);
                        stands = place;
                    }
                    var lifted = 0f;
                    if (shuffling)
                    {
                        shuffleT += Time.deltaTime / ShuffleSwing;
                        var to = Flat(place + ShuffleTo(Vector3.zero, walk / scale) * scale, up);
                        var t = Mathf.Clamp01(shuffleT);
                        stands = Vector3.Lerp(World(shuffleFromLocal), to, t * t * (3f - 2f * t));
                        lifted = ShuffleLift * scale * Mathf.Sin(t * Mathf.PI);
                        if (shuffleT >= 1f)
                        {
                            shuffling = false;
                            shuffleLocal = Local(to);
                            VrBootSteps.Step(i, to, walk.magnitude / scale);
                        }
                    }
                    else if (Shuffles(Vector3.ProjectOnPlane(place - stands, up).magnitude / scale))
                    {
                        shuffling = true;
                        shuffleT = 0f;
                        shuffleFromLocal = shuffleLocal;
                    }
                    var heightAt = Vector3.Dot(ankleAt - surfacePoint, up) + lifted;
                    ankleAt = Flat(stands, up) + up * heightAt;
                    // The knee bent the way the pose has it: with the foot at its place this is the pose itself.
                    kneeAt = Knee(hip, ankleAt, thigh, shin, kneeAt - hip);
                }
                else shufflePlaced = false;
                var toesWay = Quaternion.AngleAxis(side * KneelToeOut, up) * ahead;
                var flat = Rest(up, toesWay);
                var by = Mathf.SmoothStep(0f, 1f, kneel);
                thighTurn = Quaternion.Slerp(thighTurn, Quaternion.FromToRotation(frame * thighRest, kneeAt - hip) * frame, by);
                shinTurn = Quaternion.Slerp(shinTurn, Quaternion.FromToRotation(frame * shinRest, ankleAt - kneeAt) * frame, by);
                toeFrame = Quaternion.Slerp(footFrame, flat, by);
                footFrame = Quaternion.Slerp(footFrame, Quaternion.AngleAxis(heel, Vector3.Cross(up, toesWay)) * flat, by);
                // Where it stands is where it is planted, to step home from there when the knee comes up.
                if (kneel > 0.5f)
                {
                    foot.Placed = true;
                    foot.Stepping = false;
                    foot.Local = Local(Flat(ankleAt, up));
                    foot.Forward = toesWay;
                    foot.Up = up;
                }
            }
            Set(Upper[i], thighTurn);
            Set(Lower[i], shinTurn);
            Set(Feet[i], footFrame);
            if (Toes[i] != null) Set(Toes[i], toeFrame);
        }

        // A foot's own up, or the body's while none is known for it.
        private static Vector3 Known(Vector3 own, Vector3 up) => own.sqrMagnitude > 0.25f ? own : up;

        // The turn that takes the model's mesh to stand on `up`, facing `forward`.
        private static Quaternion Rest(Vector3 up, Vector3 forward) =>
            Quaternion.LookRotation(forward, up) * Quaternion.Inverse(meshFrame);

        private static Vector3 MeshUp => meshFrame * Vector3.up;

        // A bone turned so the mesh around it is turned by `turn` from the bind pose, by the legs' blend.
        private static void Set(Transform bone, Quaternion turn)
        {
            var index = System.Array.IndexOf(bindBones, bone);
            if (index < 0) return;
            var wantedTurn = turn * bindPoses[index].inverse.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, wantedTurn, legs);
        }

        // Where a leg joint rests in mesh space and is now in the world: the suit's own joint if it is worn, else the
        // game's bone.
        private static bool Joint(Transform bone, out Vector3 rest, out Vector3 now)
        {
            rest = now = Vector3.zero;
            if (bone == null) return false;
            if (VrSuitLocal.TryJoint(bone, out rest, out now)) return true;
            var index = System.Array.IndexOf(bindBones, bone);
            if (index < 0) return false;
            rest = bindPoses[index].inverse.GetColumn(3);
            now = bone.position;
            return true;
        }

        // World meters per mesh unit at this bone.
        private static float MeshToWorld(Transform bone)
        {
            var index = System.Array.IndexOf(bindBones, bone);
            if (index < 0) return 1f;
            return (bone.localToWorldMatrix * bindPoses[index]).lossyScale.y;
        }

        // How far the soles are below the ankles, in world meters: from the visible body's mesh (its lowest point within
        // a foot's length of the ankle in the bind pose) once, else a guess.
        private static float Sole(float unit)
        {
            var suit = VrSuitLocal.BodyRenderer;
            var mesh = suit != null ? suit.sharedMesh : skin != null ? skin.sharedMesh : null;
            if (mesh != null && mesh != soleFrom)
            {
                soleFrom = mesh;
                soleDrop = -1f;
                if (mesh.isReadable && Joint(Feet[0], out var ankleRest, out _))
                {
                    var lowest = float.MaxValue;
                    var upMesh = MeshUp;
                    var counted = 0;
                    foreach (var v in mesh.vertices)
                    {
                        var from = v - ankleRest;
                        var down = Vector3.Dot(from, upMesh);
                        if ((from - upMesh * down).sqrMagnitude > 0.3f * 0.3f) continue;
                        counted++;
                        lowest = Mathf.Min(lowest, down);
                    }
                    if (counted > 0 && -lowest > 0f && -lowest < 0.3f) soleDrop = -lowest;
                    if (logs++ < 200) Plugin.Log.LogInfo($"Magnetic boots: soles {(soleDrop >= 0f ? $"{soleDrop * 100f:0}" : "?")} (mesh units·100, ×{unit:0.00}) below the ankles, from {counted} vertices of '{mesh.name}' around the left ankle");
                }
            }
            return soleDrop >= 0f ? soleDrop * unit : SoleGuess * VrCamera.WorldScale;
        }

        // A direction snapped to the mesh axis it is nearest to, if within 20 degrees of one.
        private static Vector3 Snapped(Vector3 direction)
        {
            var best = direction.normalized;
            foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward, Vector3.left, Vector3.down, Vector3.back })
                if (Vector3.Angle(direction, axis) < 20f) best = axis;
            return best;
        }

        private static bool Find()
        {
            if (animator != null && bindBones != null && frameKnown) return true;
            var grab = GameRefs.Grab;
            if (grab == null) return false;
            animator = null;
            foreach (var each in grab.GetComponentsInChildren<Animator>(true))
                if (each != null && each.isHuman) { animator = each; break; }
            if (animator == null) return false;
            Upper[0] = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Upper[1] = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Lower[0] = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Lower[1] = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Feet[0] = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Feet[1] = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Toes[0] = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            Toes[1] = animator.GetBoneTransform(HumanBodyBones.RightToes);
            // The game's own skinned body (not one of ours) gives the bind pose.
            skin = null;
            var most = 0;
            foreach (var each in grab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (each == null || each.sharedMesh == null || each.name.StartsWith("ShipbreakerVR")) continue;
                var bones = each.bones;
                if (bones == null || System.Array.IndexOf(bones, Upper[0]) < 0 || System.Array.IndexOf(bones, Feet[0]) < 0) continue;
                if (bones.Length <= most) continue;
                most = bones.Length;
                skin = each;
            }
            if (skin == null)
            {
                Plugin.Log.LogWarning("Magnetic boots: no skinned body with the leg bones, the legs stay as the game has them");
                animator = null;
                return false;
            }
            bindBones = skin.bones;
            bindPoses = skin.sharedMesh.bindposes;
            // The mesh's own up and forward in the bind pose: hips above the ankles, toes ahead of them; each the mesh
            // axis nearest to that (the bind pose leans a few degrees, the model stands on its axes).
            var hips = (BoneRest(Upper[0]) + BoneRest(Upper[1])) * 0.5f;
            var ankles = (BoneRest(Feet[0]) + BoneRest(Feet[1])) * 0.5f;
            var upMesh = Snapped(hips - ankles);
            var toes = Toes[0] != null && Toes[1] != null ? (BoneRest(Toes[0]) + BoneRest(Toes[1])) * 0.5f : ankles + Vector3.forward;
            var forwardMesh = Vector3.ProjectOnPlane(toes - ankles, upMesh);
            if (forwardMesh.sqrMagnitude < 1e-8f) forwardMesh = Vector3.ProjectOnPlane(Vector3.forward, upMesh);
            forwardMesh = Vector3.ProjectOnPlane(Snapped(forwardMesh), upMesh).normalized;
            meshFrame = Quaternion.LookRotation(forwardMesh, upMesh);
            frameKnown = true;
            Plugin.Log.LogInfo($"Magnetic boots: legs {Upper[0]?.name}, {Lower[0]?.name}, {Feet[0]?.name}, toes {Toes[0]?.name ?? "none"}; bind pose from '{skin.name}', the mesh's up {upMesh}, forward {forwardMesh}, hips {Vector3.Distance(BoneRest(Upper[0]), BoneRest(Upper[1])) * 100f:0} and ankles {Vector3.Distance(BoneRest(Feet[0]), BoneRest(Feet[1])) * 100f:0} units·100 apart");
            return true;
        }

        private static Vector3 BoneRest(Transform bone)
        {
            var index = System.Array.IndexOf(bindBones, bone);
            return index >= 0 ? (Vector3)bindPoses[index].inverse.GetColumn(3) : Vector3.zero;
        }

        public static void Release()
        {
            On = Attached = false;
            surface = null;
            surfaceBody = null;
            frame = null;
            animator = null;
            skin = null;
            bindBones = null;
            bindPoses = null;
            frameKnown = false;
            soleFrom = null;
            legs = 0f;
            walk = wanted = Vector3.zero;
            starting = false;
            feetKnown = false;
            standKnown = false;
            FootAt[0] = FootAt[1] = default;
        }
    }
}
