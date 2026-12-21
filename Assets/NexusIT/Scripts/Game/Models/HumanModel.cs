using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Joints of a built figure, for animation (all rotate around X to swing forward/back).</summary>
    public sealed class HumanRig
    {
        public Transform root, body, head, armL, armR, elbowL, elbowR, legL, legR, kneeL, kneeR;

        /// <summary>Walk cycle (phase in radians), idle sway, or arms forward when carrying something.</summary>
        public void Pose(float phase, float walk01, bool carrying, float dt)
        {
            float s = Mathf.Sin(phase) * walk01, c = Mathf.Cos(phase);
            var legLr = Quaternion.Euler(s * 30f, 0, 0);
            var legRr = Quaternion.Euler(-s * 30f, 0, 0);
            // The knee bends while the leg swings back and lifts.
            var kneeLr = Quaternion.Euler(Mathf.Max(0f, -s) * 50f * walk01 + 4f, 0, 0);
            var kneeRr = Quaternion.Euler(Mathf.Max(0f, s) * 50f * walk01 + 4f, 0, 0);
            Quaternion armLr, armRr, elbowLr, elbowRr;
            if (carrying)
            {
                armLr = Quaternion.Euler(-55f, 0, 6f);
                armRr = Quaternion.Euler(-55f, 0, -6f);
                elbowLr = elbowRr = Quaternion.Euler(-35f, 0, 0);
            }
            else
            {
                armLr = Quaternion.Euler(-s * 24f, 0, 5f);
                armRr = Quaternion.Euler(s * 24f, 0, -5f);
                elbowLr = Quaternion.Euler(-12f - Mathf.Max(0f, s) * 25f, 0, 0);
                elbowRr = Quaternion.Euler(-12f - Mathf.Max(0f, -s) * 25f, 0, 0);
            }
            float k = 1f - Mathf.Exp(-12f * dt);
            armL.localRotation = Quaternion.Slerp(armL.localRotation, armLr, k);
            armR.localRotation = Quaternion.Slerp(armR.localRotation, armRr, k);
            elbowL.localRotation = Quaternion.Slerp(elbowL.localRotation, elbowLr, k);
            elbowR.localRotation = Quaternion.Slerp(elbowR.localRotation, elbowRr, k);
            legL.localRotation = Quaternion.Slerp(legL.localRotation, legLr, k);
            legR.localRotation = Quaternion.Slerp(legR.localRotation, legRr, k);
            kneeL.localRotation = Quaternion.Slerp(kneeL.localRotation, kneeLr, k);
            kneeR.localRotation = Quaternion.Slerp(kneeR.localRotation, kneeRr, k);
            body.localPosition = new Vector3(0, Mathf.Abs(c) * 0.035f * walk01, 0);
        }
    }

    public struct HumanLook
    {
        public Color skin, hair, shirt, pants, shoes;
        public int hairStyle;      // 0 short, 1 long, 2 bun, 3 cap
        public Color? accent;      // cap / logo colour
    }

    /// <summary>
    /// A person built from smooth parts: capsule limbs with shoulder, elbow, hip and knee joints, hands with thumbs,
    /// shoes with soles, a face with eyes, brows, nose and ears, and several hair styles. About 1.75 m tall, feet at y = 0,
    /// facing +Z. Used for the staff and for co-op partners.
    /// </summary>
    public static class HumanModel
    {
        public static readonly Color[] HairColors = { new Color(0.12f, 0.09f, 0.07f), new Color(0.45f, 0.3f, 0.15f), new Color(0.8f, 0.65f, 0.35f), new Color(0.2f, 0.2f, 0.22f), new Color(0.55f, 0.2f, 0.1f) };
        public static readonly Color[] SkinColors = { new Color(0.96f, 0.8f, 0.68f), new Color(0.85f, 0.65f, 0.5f), new Color(0.62f, 0.44f, 0.32f), new Color(0.42f, 0.29f, 0.2f) };

        public static HumanRig Build(Transform parent, HumanLook look)
        {
            var skin = Mats.Get(look.skin, 0.35f);
            var hair = Mats.Get(look.hair, 0.25f);
            var shirt = Mats.Get(look.shirt, 0.2f);
            var pants = Mats.Get(look.pants, 0.2f);
            var shoes = Mats.Get(look.shoes, 0.45f);
            var sole = Mats.Get(new Color(0.08f, 0.08f, 0.08f), 0.2f);
            var white = Mats.Get(new Color(0.95f, 0.95f, 0.93f), 0.6f);
            var dark = Mats.Get(new Color(0.06f, 0.05f, 0.05f), 0.7f);

            var rig = new HumanRig { root = parent };
            rig.body = Pivot(parent, "Body", Vector3.zero);
            var b = rig.body;

            // Torso: hips (trousers), waist, chest, shoulders – rounded boxes so the silhouette tapers.
            Prim.RoundBox(b, "Hips", new Vector3(0, 0.98f, 0), new Vector3(0.33f, 0.17f, 0.21f), pants, 0.07f);
            Prim.RoundBox(b, "Belt", new Vector3(0, 1.06f, 0), new Vector3(0.325f, 0.035f, 0.205f), Mats.Get(new Color(0.12f, 0.1f, 0.08f), 0.5f), 0.017f);
            Prim.RoundBox(b, "Waist", new Vector3(0, 1.16f, 0), new Vector3(0.31f, 0.22f, 0.2f), shirt, 0.08f);
            Prim.RoundBox(b, "Chest", new Vector3(0, 1.34f, 0.005f), new Vector3(0.39f, 0.27f, 0.23f), shirt, 0.09f);
            Prim.Sphere(b, "ShoulderL", new Vector3(-0.19f, 1.44f, 0), new Vector3(0.13f, 0.12f, 0.15f), shirt);
            Prim.Sphere(b, "ShoulderR", new Vector3(0.19f, 1.44f, 0), new Vector3(0.13f, 0.12f, 0.15f), shirt);
            Prim.Box(b, "Collar", new Vector3(0, 1.48f, 0.01f), new Vector3(0.17f, 0.03f, 0.15f), shirt, false);
            if (look.accent.HasValue)
                Prim.Box(b, "Logo", new Vector3(-0.09f, 1.38f, 0.118f), new Vector3(0.07f, 0.035f, 0.004f), Mats.Get(Color.white, look.accent.Value * 0.6f, 0.5f), false);

            // Head on a neck pivot (nods and turns).
            rig.head = Pivot(b, "Head", new Vector3(0, 1.5f, 0));
            var h = rig.head;
            Capsule(h, "Neck", new Vector3(0, 0.05f, 0), 0.085f, 0.1f, skin);
            Prim.Sphere(h, "Skull", new Vector3(0, 0.18f, 0), new Vector3(0.2f, 0.235f, 0.22f), skin);
            Prim.Sphere(h, "Jaw", new Vector3(0, 0.12f, 0.025f), new Vector3(0.16f, 0.12f, 0.16f), skin);
            Prim.Box(h, "Nose", new Vector3(0, 0.165f, 0.11f), new Vector3(0.028f, 0.045f, 0.03f), skin, false);
            Prim.Sphere(h, "EarL", new Vector3(-0.1f, 0.17f, 0), new Vector3(0.025f, 0.055f, 0.04f), skin);
            Prim.Sphere(h, "EarR", new Vector3(0.1f, 0.17f, 0), new Vector3(0.025f, 0.055f, 0.04f), skin);
            for (int side = -1; side <= 1; side += 2)
            {
                string n = side < 0 ? "L" : "R";
                Prim.Sphere(h, "Eye" + n, new Vector3(side * 0.042f, 0.195f, 0.093f), new Vector3(0.034f, 0.026f, 0.02f), white);
                Prim.Sphere(h, "Pupil" + n, new Vector3(side * 0.042f, 0.195f, 0.103f), new Vector3(0.015f, 0.015f, 0.008f), dark);
                Prim.Box(h, "Brow" + n, new Vector3(side * 0.043f, 0.223f, 0.1f), new Vector3(0.04f, 0.009f, 0.012f), hair, false);
            }
            Prim.Box(h, "Mouth", new Vector3(0, 0.115f, 0.1f), new Vector3(0.04f, 0.007f, 0.01f), Mats.Get(look.skin * 0.6f, 0.4f), false);
            Hair(h, look, hair);

            // Arms: shoulder → upper arm → elbow → forearm → hand.
            rig.armL = Arm(b, -1, shirt, skin, out rig.elbowL);
            rig.armR = Arm(b, 1, shirt, skin, out rig.elbowR);
            // Legs: hip → thigh → knee → shin → shoe.
            rig.legL = Leg(parent, -1, pants, shoes, sole, out rig.kneeL);
            rig.legR = Leg(parent, 1, pants, shoes, sole, out rig.kneeR);
            return rig;
        }

        static void Hair(Transform h, HumanLook look, Material hair)
        {
            switch (look.hairStyle)
            {
                case 1: // long
                    Prim.Sphere(h, "Hair", new Vector3(0, 0.215f, -0.012f), new Vector3(0.218f, 0.2f, 0.235f), hair);
                    Prim.Box(h, "HairBack", new Vector3(0, 0.1f, -0.075f), new Vector3(0.2f, 0.24f, 0.07f), hair, false);
                    break;
                case 2: // bun
                    Prim.Sphere(h, "Hair", new Vector3(0, 0.215f, -0.012f), new Vector3(0.215f, 0.19f, 0.232f), hair);
                    Prim.Sphere(h, "Bun", new Vector3(0, 0.3f, -0.08f), new Vector3(0.09f, 0.09f, 0.09f), hair);
                    break;
                case 3: // cap
                {
                    var capMat = Mats.Get(look.accent ?? new Color(0.15f, 0.2f, 0.3f), 0.3f);
                    Prim.Sphere(h, "Hair", new Vector3(0, 0.2f, -0.02f), new Vector3(0.212f, 0.17f, 0.228f), hair);
                    Prim.Sphere(h, "Cap", new Vector3(0, 0.25f, -0.005f), new Vector3(0.222f, 0.15f, 0.235f), capMat);
                    Prim.Box(h, "Brim", new Vector3(0, 0.255f, 0.12f), new Vector3(0.17f, 0.012f, 0.1f), capMat, false);
                    break;
                }
                default: // short
                    Prim.Sphere(h, "Hair", new Vector3(0, 0.225f, -0.015f), new Vector3(0.214f, 0.18f, 0.232f), hair);
                    break;
            }
        }

        static Transform Arm(Transform body, int side, Material sleeve, Material skin, out Transform elbow)
        {
            var shoulder = Pivot(body, side < 0 ? "ArmL" : "ArmR", new Vector3(side * 0.225f, 1.44f, 0));
            Capsule(shoulder, "UpperArm", new Vector3(0, -0.14f, 0), 0.095f, 0.3f, sleeve);
            elbow = Pivot(shoulder, "Elbow", new Vector3(0, -0.28f, 0));
            Capsule(elbow, "Forearm", new Vector3(0, -0.12f, 0), 0.078f, 0.27f, skin);
            var hand = Pivot(elbow, "Hand", new Vector3(0, -0.27f, 0));
            Prim.Box(hand, "Palm", new Vector3(0, -0.03f, 0.005f), new Vector3(0.035f, 0.09f, 0.075f), skin, false);
            Prim.Box(hand, "Fingers", new Vector3(0, -0.085f, 0.008f), new Vector3(0.03f, 0.05f, 0.07f), skin, false);
            Prim.Box(hand, "Thumb", new Vector3(-side * 0.01f, -0.04f, 0.045f), new Vector3(0.022f, 0.05f, 0.022f), skin, false);
            return shoulder;
        }

        static Transform Leg(Transform root, int side, Material pants, Material shoes, Material sole, out Transform knee)
        {
            var hip = Pivot(root, side < 0 ? "LegL" : "LegR", new Vector3(side * 0.09f, 0.94f, 0));
            Capsule(hip, "Thigh", new Vector3(0, -0.22f, 0), 0.14f, 0.48f, pants);
            knee = Pivot(hip, "Knee", new Vector3(0, -0.45f, 0));
            Capsule(knee, "Shin", new Vector3(0, -0.2f, 0), 0.115f, 0.44f, pants);
            Prim.Box(knee, "Shoe", new Vector3(0, -0.425f, 0.045f), new Vector3(0.11f, 0.075f, 0.26f), shoes, false);
            Prim.Box(knee, "Sole", new Vector3(0, -0.465f, 0.045f), new Vector3(0.115f, 0.02f, 0.265f), sole, false);
            return hip;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>A capsule of the given diameter and total length, standing along local Y.</summary>
        static GameObject Capsule(Transform parent, string name, Vector3 pos, float diameter, float length, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
