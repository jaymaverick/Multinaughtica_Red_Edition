using System.Collections.Generic;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A held pose of the player's animator, taken from the local body and put on the copy that the others see (a player lying in a bed). It is the bools that are on and the state of
///     every layer with its time, so the copy needs no knowledge of the game's parameter or state names: it ends up in the same state of the same controller.
/// </summary>
public static class AnimatorPose
{
    public static void Capture(Animator animator, List<string> bools, List<int> states, List<float> times)
    {
        if (!animator)
        {
            return;
        }

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool && animator.GetBool(parameter.nameHash))
            {
                bools.Add(parameter.name);
            }
        }

        for (int layer = 0; layer < animator.layerCount; layer++)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            states.Add(state.fullPathHash);
            // A looping state at the same point of its loop, a state that plays once at its end (where it holds)
            times.Add(state.loop ? Mathf.Repeat(state.normalizedTime, 1f) : Mathf.Clamp01(state.normalizedTime));
        }
    }

    /// <summary>The value of every bool of the animator, to be given back with <see cref="RestoreBools" />.</summary>
    public static Dictionary<int, bool> SaveBools(Animator animator)
    {
        Dictionary<int, bool> saved = [];
        if (!animator)
        {
            return saved;
        }

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool)
            {
                saved[parameter.nameHash] = animator.GetBool(parameter.nameHash);
            }
        }
        return saved;
    }

    public static void RestoreBools(Animator animator, Dictionary<int, bool> saved)
    {
        if (!animator)
        {
            return;
        }

        foreach (KeyValuePair<int, bool> pair in saved)
        {
            animator.SetBool(pair.Key, pair.Value);
        }
    }

    /// <returns>The number of layers whose state the animator has and that were put in it.</returns>
    public static int Apply(Animator animator, IReadOnlyList<string> bools, IReadOnlyList<int> states, IReadOnlyList<float> times)
    {
        if (!animator)
        {
            return 0;
        }

        foreach (string name in bools)
        {
            animator.SetBool(name, true);
        }

        int applied = 0;
        int layers = Mathf.Min(animator.layerCount, Mathf.Min(states.Count, times.Count));
        for (int layer = 0; layer < layers; layer++)
        {
            if (animator.HasState(layer, states[layer]))
            {
                animator.Play(states[layer], layer, times[layer]);
                applied++;
            }
        }
        // At once, not at the next frame: the copy is never drawn standing in the bed
        animator.Update(0f);
        return applied;
    }
}
