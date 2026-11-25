using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Records Time.unscaledDeltaTime of every frame while it is on a GameObject (plan 14, play checks: an eval snippet runs
    /// within one frame and cannot sample the frames that follow). Add it, read <see cref="Seconds"/> later, destroy it.
    /// </summary>
    public sealed class FrameTimeProbe : MonoBehaviour
    {
        public readonly List<float> Seconds = new List<float>();
        void Update() => Seconds.Add(Time.unscaledDeltaTime);
    }
}
