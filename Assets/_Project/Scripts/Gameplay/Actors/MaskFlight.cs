using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>ANIMADOR: voo da mascara (ver ActorRig.FlyMask em MaskFly.cs).</summary>
    public sealed class MaskFlight : MonoBehaviour
    {
        const float Up = 6f, Out = 2.2f, G = 24f, Spins = 1.5f, Step = 1f / 12;   // sobe ~0,75 m acima do rosto, ~0,7 s, ~1,5 m para longe
        Transform home; Vector3 homePos, homeScale; Quaternion homeRot; bool saved;
        Vector3 p0, v0, axis; float t, acc, floorY, flight; bool flying, landed;

        public void Launch(Transform owner, Vector3 away)
        {
            if (!saved) { home = transform.parent; homePos = transform.localPosition; homeRot = transform.localRotation; homeScale = transform.localScale; saved = true; }
            if (flying || landed) return;
            away.y = 0; away = away.sqrMagnitude > 1e-4f ? away.normalized : -owner.forward;
            floorY = owner.position.y + 0.03f;
            transform.SetParent(owner.parent, true);   // fica no mundo (o rig do mascarado pode ser desligado depois); mantem a escala do mundo
            p0 = transform.position; v0 = away * Out + Vector3.up * Up;
            axis = Vector3.Cross(Vector3.up, away); if (axis.sqrMagnitude < 1e-4f) axis = Vector3.right;
            // tempo ate o chao: p0.y + Up t - G t^2 / 2 = floorY
            float dy = p0.y - floorY; flight = (Up + Mathf.Sqrt(Up * Up + 2 * G * Mathf.Max(0, dy))) / G;
            t = 0; acc = 0; flying = true; landed = false;
            Pose(0);
        }

        public void ResetToFace()
        {
            if (!saved) return;
            flying = landed = false;
            transform.SetParent(home, false);
            transform.localPosition = homePos; transform.localRotation = homeRot; transform.localScale = homeScale;
        }

        void Update()
        {
            if (!flying) return;
            acc += Time.deltaTime;
            while (acc >= Step && flying) { acc -= Step; t += Step; if (t >= flight) { t = flight; flying = false; landed = true; } }
            Pose(t);
        }

        void Pose(float tt)
        {
            var p = p0 + v0 * tt + Vector3.down * (0.5f * G * tt * tt);
            if (landed) p.y = floorY;
            transform.position = p;
            float k = flight > 0 ? tt / flight : 1;
            // gira no ar e assenta deitada (rosto para cima) no fim
            transform.rotation = landed ? Quaternion.LookRotation(Vector3.up, Vector3.Cross(axis, Vector3.up)) * Quaternion.Euler(0, 0, 15)
                                        : Quaternion.AngleAxis(-360f * Spins * k, axis) * homeWorldRot();
        }

        Quaternion homeWorldRot() => home ? home.rotation * homeRot : Quaternion.identity;
    }
}
