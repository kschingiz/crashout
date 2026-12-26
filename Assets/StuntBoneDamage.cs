using UnityEngine;

// Spine and ribs share a torso body, but front/back contacts track separate fractures.
internal sealed class StuntBoneDamage
{
    internal static readonly string[] Bones = { "head", "spine_02", "pelvis", "upperarm_l", "lowerarm_l", "upperarm_r", "lowerarm_r", "thigh_l", "calf_l", "thigh_r", "calf_r", "spine" };
    internal static readonly string[] Names = { "SKULL", "RIB CAGE", "PELVIS", "LEFT UPPER ARM", "LEFT FOREARM", "RIGHT UPPER ARM", "RIGHT FOREARM", "LEFT THIGH", "LEFT SHIN", "RIGHT THIGH", "RIGHT SHIN", "SPINE" };
    readonly bool[] broken = new bool[Bones.Length];
    readonly float[] pendingStrengths = new float[Bones.Length];
    readonly Vector3[] pendingPoints = new Vector3[Bones.Length];
    internal int Count { get; private set; }
    internal int Active { get; private set; } = -1;
    internal Vector3 ImpactPoint { get; private set; }
    internal float Remaining { get; private set; }
    internal float Progress => 1f - Remaining / Duration;
    internal bool HasPresentation => Remaining > 0f || BestPending() >= 0;
    internal const float Duration = 1.05f;
    internal const float CollectSeconds = .14f;
    float collectRemaining, quietRemaining;
    int shownInSequence;
    bool sequenceOpen;
    internal const int MaxSequenceBreaks = 2;
    bool hasCoreBreak;

    internal bool IsBroken(int index) => broken[index];
    internal static float Threshold(int index) => index == 0 ? 10f : index < 3 || index == 11 ? 13f : 11f;
    internal static int Priority(int index) => index is 0 or 2 or 11 ? 3 : index == 1 ? 2 : 1;

    internal bool Record(string bone, float normalSpeed, float impulsePerMass, Vector3 point)
    {
        int index = System.Array.IndexOf(Bones, bone);
        if (index < 0 || broken[index] || !float.IsFinite(normalSpeed) || !float.IsFinite(impulsePerMass)) return false;
        // Require both approach speed and a real transfer of momentum: grazing brushes do not break bones.
        if (normalSpeed < Threshold(index) || impulsePerMass < 3.5f) return false;
        broken[index] = true;
        Count++;
        if (Priority(index) == 1 && hasCoreBreak) return true;
        if (Priority(index) >= 2)
        {
            hasCoreBreak = true;
            for (int i = 0; i < Bones.Length; i++)
                if (Priority(i) == 1) pendingStrengths[i] = 0f;
        }
        if (quietRemaining > 0f || (sequenceOpen && shownInSequence >= MaxSequenceBreaks)) return true;
        if (Active < 0 && BestPending() < 0) collectRemaining = CollectSeconds;
        pendingStrengths[index] = normalSpeed;
        pendingPoints[index] = point;
        return true;
    }

    int BestPending()
    {
        int best = -1;
        for (int i = 0; i < Bones.Length; i++)
        {
            if (pendingStrengths[i] <= 0f) continue;
            if (best < 0 || Priority(i) > Priority(best) ||
                (Priority(i) == Priority(best) && pendingStrengths[i] > pendingStrengths[best])) best = i;
        }
        return best;
    }

    internal bool Tick(float delta)
    {
        Remaining = Mathf.Max(0f, Remaining - delta);
        quietRemaining = Mathf.Max(0f, quietRemaining - delta);
        collectRemaining = Mathf.Max(0f, collectRemaining - delta);
        int next = BestPending();
        // A later torso/head impact replaces an early limb close-up; core animations finish in sequence.
        if (Remaining > 0f && !(Priority(Active) == 1 && next >= 0 && Priority(next) >= 2)) return false;
        Active = -1;
        if (next < 0)
        {
            if (sequenceOpen) quietRemaining = .4f;
            sequenceOpen = false;
            shownInSequence = 0;
            return false;
        }
        if (collectRemaining > 0f) return false;
        bool started = !sequenceOpen;
        sequenceOpen = true;
        shownInSequence++;
        Active = next;
        ImpactPoint = pendingPoints[next];
        Remaining = Duration;
        pendingStrengths[next] = 0f;
        if (shownInSequence >= MaxSequenceBreaks)
            System.Array.Clear(pendingStrengths, 0, pendingStrengths.Length);
        return started;
    }

    internal void EndPresentation()
    {
        Remaining = collectRemaining = quietRemaining = 0f;
        Active = -1;
        sequenceOpen = false;
        shownInSequence = 0;
        System.Array.Clear(pendingStrengths, 0, pendingStrengths.Length);
    }
}
