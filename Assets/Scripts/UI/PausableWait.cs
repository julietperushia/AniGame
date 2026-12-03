using UnityEngine;

/// <summary>
/// WaitForSecondsRealtime that stops counting while the battle is held (a tour or its offer is on screen),
/// so battle playback really pauses during the battle tutorial.
/// </summary>
public class PausableWait : CustomYieldInstruction
{
    float left, last;

    public PausableWait(float seconds)
    {
        left = seconds;
        last = Time.realtimeSinceStartup;
    }

    public override bool keepWaiting
    {
        get
        {
            float now = Time.realtimeSinceStartup;
            if (!TutorialRunner.HoldBattle) left -= now - last;
            last = now;
            return left > 0f;
        }
    }
}
