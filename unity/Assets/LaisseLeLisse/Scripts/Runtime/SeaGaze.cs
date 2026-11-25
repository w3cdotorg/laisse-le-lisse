using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// The eye follows the stone (plan 18, amendment A). The camera's depth of field is set for the hand (sharp from 0.3 to 2 m,
    /// the far blur full at 25 m), so a ring at 14 m is a pale smudge. While something flies toward the water or a ring lives, the far focus
    /// range goes out to sea (<see cref="FarStartOut"/> to <see cref="FarEndOut"/>), quickly; when it is over it comes back
    /// slowly, to the exact rest values. It writes the volume's RUNTIME profile (<c>Volume.profile</c>, never the shared asset,
    /// which a play must not dirty). Nothing allocates per frame: <see cref="Tick"/> reads two counters and writes two floats.
    /// </summary>
    public sealed class SeaGaze : MonoBehaviour
    {
        public const float FarStartOut = 30f, FarEndOut = 90f, InSeconds = 0.3f, OutSeconds = 1.2f;
        /// <summary>The far focus while looking up at the sky (plan 25): the stars stay sharp (the day's 2 to 25 m blurs them).</summary>
        public const float SkyFarStart = 3000f, SkyFarEnd = 9000f;

        /// <summary>The near blur during a lick (plan 27): the thing comes to 28 cm and a tongue nearer still; at rest everything under 0.3 m is soft. By eye, 2026-11-24: the stone sharp, the tongue softer toward the mouth.</summary>
        public const float NearStartLick = 0.05f, NearEndLick = 0.2f;

        /// <summary>How far the held thing is on its way to the mouth, 0..1 (plan 27); set by the session each frame.</summary>
        public float Near01;

        /// <summary>How far the gaze is on the sky, 0..1 (plan 25); set by <see cref="LieDown"/> each frame.</summary>
        public float Sky01;

        /// <summary>The post-processing volume the dresser uses.</summary>
        public Volume Volume;
        public ThrownThings Thrown;
        public WaterRings Rings;

        DepthOfField dof;
        Volume ensuredFor;
        float restStart, restEnd, out01, restNearStart, restNearEnd;
        bool nearWritten;   // the near range is not at its rest
        bool written;     // something other than the rest values is in the profile
        bool restGiven;   // SetRest has said what the rest is: the profile's own values are no longer read as such

        /// <summary>0 at rest, 1 with the eye fully out at sea.</summary>
        public float Out01 => out01;

        void Awake() => Ensure();
        void Update() => Tick(Time.deltaTime);
        void OnDisable() => Restore();
        void OnDestroy() => Restore();

        /// <summary>
        /// Idempotent: takes the depth of field of the volume's runtime profile and remembers its far focus range as the rest
        /// values (once per volume: a second call does not mistake an out value for the rest). No volume, or no depth of field: nothing.
        /// </summary>
        public void Ensure()
        {
            if (Volume == null) { dof = null; ensuredFor = null; return; }
            if (ensuredFor == Volume && dof != null) return;
            RestoreNear();   // another volume: the one it leaves gets its near range back
            ensuredFor = Volume;
            dof = null;
            if (Volume.profile != null && Volume.profile.TryGet<DepthOfField>(out var found))
            {
                dof = found;
                if (restGiven) { if (out01 <= 0f) WriteRest(); }   // a rest was given before the depth of field was found: it wins over what the profile holds
                else { restStart = found.farFocusStart.value; restEnd = found.farFocusEnd.value; }
                restNearStart = found.nearFocusStart.value; restNearEnd = found.nearFocusEnd.value; nearWritten = false;
                written = false;
            }
        }

        /// <summary>
        /// The far focus range at rest changes (each beach has its own: the night keeps its horizon sharp). At rest it is written at once;
        /// while the eye is out, the blend it is already doing ends on the new values. Safe before <see cref="Ensure"/> has found the depth of field.
        /// </summary>
        public void SetRest(float start, float end)
        {
            restStart = start; restEnd = end; restGiven = true;
            if (dof != null && out01 <= 0f) { WriteRest(); written = false; }
        }

        void WriteRest()
        {
            dof.farFocusStart.value = restStart; dof.farFocusEnd.value = restEnd;
            dof.farFocusStart.overrideState = true; dof.farFocusEnd.overrideState = true;
        }

        public void Tick(float dt)
        {
            if (ensuredFor != Volume || (dof == null && Volume != null)) Ensure();
            bool wanted = (Thrown != null && Thrown.AtSea > 0) || (Rings != null && Rings.Live > 0);
            out01 = Step(out01, wanted, dt);
            if (dof == null) return;
            float near = Mathf.Clamp01(Near01);
            if (near > 0f)
            {
                dof.nearFocusStart.value = Mathf.Lerp(restNearStart, NearStartLick, near); dof.nearFocusEnd.value = Mathf.Lerp(restNearEnd, NearEndLick, near);
                dof.nearFocusStart.overrideState = true; dof.nearFocusEnd.overrideState = true;
                nearWritten = true;
            }
            else if (nearWritten) RestoreNear();
            float sky = Mathf.Clamp01(Sky01);
            if (out01 > 0f || sky > 0f)
            {
                // the eye goes out to sea or up to the sky, never in: a rest already farther than the out value (the night's) stays where it is;
                // when both are asked for, the farther of the two wins
                float start = Far(restStart, Mathf.Max(FarStartOut, restStart), out01);
                float end = Far(restEnd, Mathf.Max(FarEndOut, restEnd), out01);
                dof.farFocusStart.value = Mathf.Max(start, Far(restStart, Mathf.Max(SkyFarStart, restStart), sky));
                dof.farFocusEnd.value = Mathf.Max(end, Far(restEnd, Mathf.Max(SkyFarEnd, restEnd), sky));
                written = true;
            }
            else if (written) Restore();
        }

        /// <summary>The rest values back, exactly (also on disable and destroy).</summary>
        public void Restore()
        {
            RestoreNear();
            if (dof == null || !written) return;
            dof.farFocusStart.value = restStart;
            dof.farFocusEnd.value = restEnd;
            written = false;
        }

        void RestoreNear()
        {
            if (dof == null || !nearWritten) return;
            dof.nearFocusStart.value = restNearStart; dof.nearFocusEnd.value = restNearEnd;
            nearWritten = false;
        }

        /// <summary>Toward 1 over <see cref="InSeconds"/> when wanted, toward 0 over <see cref="OutSeconds"/> otherwise, clamped to 0..1.</summary>
        public static float Step(float out01, bool wanted, float dt)
        {
            out01 = Mathf.Clamp01(out01);
            if (dt <= 0f) return out01;
            return wanted ? Mathf.Min(1f, out01 + dt / InSeconds) : Mathf.Max(0f, out01 - dt / OutSeconds);
        }

        /// <summary>A smoothstep blend from the rest value to the out value.</summary>
        public static float Far(float rest, float outValue, float out01)
        {
            float t = Mathf.Clamp01(out01), k = t * t * (3f - 2f * t);
            return Mathf.Lerp(rest, outValue, k);
        }
    }
}
