// Timing of the Sniper's straight shot, shared by the clip (SniperSetup), the rifle (SniperRig) and the AI
// (AndroidEnemy.Sniper.cs), as AndroidThrust is for the thrust.
//   0 .. Lock          the rifle comes up and follows the player, a thin laser sight on him
//   Lock .. Fire       the line is frozen: eyes flash, the laser turns bright. Get off the line now
//   Fire               one bolt, exactly along the laser
//   Fire .. RecoilEnd  the kick
//   .. Length          recovery, the punish window
public static class SniperShot
{
    public const float RaiseEnd = 0.3f, Lock = 0.8f, Fire = 1.2f, RecoilEnd = 1.4f, Length = 1.95f;
}
