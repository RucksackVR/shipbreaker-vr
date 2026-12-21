using System.Collections.Generic;
using UnityEngine;

namespace ShipbreakerVR
{
    // The forearm's turn spread along the sleeve (Raik, 2026-12-11, snapshots 232816 to 232901: "the right wrist looks
    // twisted, and at the elbow too"). In the game's arms (geo_arms) everything from 45 to 85 percent of the forearm
    // (the sleeve's end, the cuff, the wrist device) hangs on the forearm's twist bone alone, the rest of the sleeve on
    // the elbow, with the change between them in 4 to 5 cm below the elbow; and some of the wrist's rim still hangs on
    // the elbow. With the twist bone taking half the hand's turn (VrHands.Twist), half of it was in the 3 cm between the
    // hand and the device, the other half in those few centimeters below the elbow. Measured on a rebuilt arm, the hand
    // turned 100 degrees: a third of the wrist's skin stretched more than 1.6 times, the worst 3.7 times.
    // Now the twist bone takes all of the hand's turn (VrHands.TwistShare), so the device turns with the hand as a
    // watch does, and the arms draw a copy of their mesh in which what hung on the elbow or the twist bone hangs on a
    // chain of joints from the elbow to the twist bone instead: the elbow, Steps - 1 joints of our own between, the
    // twist bone. Along the forearm from SpreadFrom to SpreadTo of its length a vertex goes from the elbow's end of
    // the chain to the twist bone's, beyond that all of it on the twist bone, so the turn is spread over the sleeve and
    // the wrist keeps none. Each joint of ours turns that share of the twist bone's turn about the forearm (LateUpdate).
    // Nothing of the game's files changes: the weights come from the game's own mesh at run time, and the arms get
    // their mesh and bones back when VR stops.
    internal static class VrForearmSkin
    {
        static VrForearmSkin() => VrSession.OnUnload("forearm skin", Release);

        private const string ArmsName = "geo_arms";
        // Joints from the elbow to the twist bone, both counted: 3 steps are two joints of our own.
        internal const int Steps = 3;
        // Where along the forearm (0 at the elbow, 1 at the wrist) the turn starts and where it is whole.
        internal const float SpreadFrom = 0.05f;
        internal const float SpreadTo = 0.48f;
        // The most our joints follow the twist bone round, in degrees either way: past half a turn the angle is followed
        // on from the last frame's, not taken the short way round, which would flip the sleeve.
        private const float MostAngle = 240f;
        private const float Some = 1e-4f;

        private sealed class Side
        {
            public string Name;
            public Transform Elbow;
            public Transform Twist;
            public Transform[] Joints;
            // The twist bone's turn against the elbow in the bind pose, and the forearm's axis in its own axes there.
            public Quaternion Rest;
            public Vector3 Axis;
            public float Angle;
            public bool Logged;
        }

        private sealed class Dressed
        {
            public SkinnedMeshRenderer Renderer;
            // The renderer's own bones and those with our joints after them.
            public Transform[] OwnBones;
            public Transform[] Bones;
            public bool Extended;
            public readonly List<Side> Sides = new List<Side>();
        }

        // By the instance id of a mesh a renderer had: our copy, or null when it needs none.
        private static readonly Dictionary<int, Mesh> Copies = new Dictionary<int, Mesh>();
        // Our copies, with the mesh each was made from.
        private static readonly Dictionary<Mesh, Mesh> Sources = new Dictionary<Mesh, Mesh>();
        // How many bind poses a mesh has, by its instance id (asked once: the property copies the array).
        private static readonly Dictionary<int, int> BindCounts = new Dictionary<int, int>();
        private static readonly List<Dressed> Worn = new List<Dressed>();
        private static float nextLook;
        private static int logs;

        // From VrFrame, each frame: the arms dressed while VR runs, given back when it stops.
        public static void Update()
        {
            if (!VrXr.IsRunning)
            {
                GiveBack();
                return;
            }
            // A mesh without our joints' bind poses (another part of the mod drew one of its own): the bones as they were.
            for (var i = Worn.Count - 1; i >= 0; i--)
            {
                var d = Worn[i];
                if (d.Renderer == null)
                {
                    Forget(d);
                    Worn.RemoveAt(i);
                    continue;
                }
                var mesh = d.Renderer.sharedMesh;
                var ours = mesh != null && BindCount(mesh) == d.Bones.Length;
                if (ours != d.Extended)
                {
                    d.Renderer.bones = ours ? d.Bones : d.OwnBones;
                    d.Extended = ours;
                }
            }
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            foreach (var renderer in Object.FindObjectsOfType<SkinnedMeshRenderer>())
            {
                if (renderer.name != ArmsName || renderer.sharedMesh == null) continue;
                var own = renderer.sharedMesh;
                var d = Worn.Find(w => w.Renderer == renderer);
                if (d != null && d.Extended) continue;
                if (Sources.ContainsKey(own)) continue;
                if (d == null)
                {
                    d = Dress(renderer);
                    if (d == null) continue;
                    Worn.Add(d);
                }
                if (BindCount(own) != d.OwnBones.Length) continue;
                if (!Copies.TryGetValue(own.GetInstanceID(), out var copy))
                {
                    copy = Copy(d, own);
                    Copies[own.GetInstanceID()] = copy;
                    if (copy != null) Sources[copy] = own;
                }
                if (copy == null) continue;
                renderer.sharedMesh = copy;
                renderer.bones = d.Bones;
                d.Extended = true;
            }
        }

        // For what else builds on the arms (VrSuitLocal: the suit's bones, the caps' mesh): the mesh and the bones the
        // renderer has without ours, so nothing of ours gets into what is built from them.
        public static void Own(SkinnedMeshRenderer renderer, out Mesh mesh, out Transform[] bones)
        {
            mesh = renderer.sharedMesh;
            bones = renderer.bones;
            if (mesh != null && Sources.TryGetValue(mesh, out var own)) mesh = own;
            var d = Worn.Find(w => w.Renderer == renderer);
            if (d != null) bones = d.OwnBones;
        }

        // From VrFrame, after the hands (VrHands.Twist turned the twist bones): each joint of ours its share of its twist
        // bone's turn about the forearm.
        public static void LateUpdate()
        {
            foreach (var d in Worn)
            {
                if (!d.Extended || d.Renderer == null) continue;
                foreach (var s in d.Sides)
                {
                    if (s.Elbow == null || s.Twist == null) continue;
                    var rigid = s.Elbow.rotation * s.Rest;
                    var angle = Follow(TurnAbout(Quaternion.Inverse(rigid) * s.Twist.rotation, s.Axis), s.Angle);
                    s.Angle = angle;
                    for (var j = 0; j < s.Joints.Length; j++)
                    {
                        var joint = s.Joints[j];
                        if (joint == null) continue;
                        joint.localPosition = s.Twist.localPosition;
                        joint.rotation = rigid * Quaternion.AngleAxis(angle * (j + 1) / Steps, s.Axis);
                    }
                    if (!s.Logged && Mathf.Abs(angle) > 45f && logs++ < 20)
                    {
                        s.Logged = true;
                        Plugin.Log.LogInfo($"Forearm skin: the {s.Name} forearm turned {angle:0} degrees, spread along the sleeve ({string.Join(", ", Shares(angle))} degrees)");
                    }
                }
            }
        }

        private static IEnumerable<string> Shares(float angle)
        {
            for (var j = 1; j <= Steps; j++) yield return (angle * j / Steps).ToString("0");
        }

        // The turn of `turn` about `axis` (unit), in degrees from -180 to 180.
        internal static float TurnAbout(Quaternion turn, Vector3 axis)
        {
            var along = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis);
            var angle = 2f * Mathf.Atan2(along, turn.w) * Mathf.Rad2Deg;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }

        // The angle on from the last one: of `angle` and its whole turns more or less, the nearest to `last`, as long as
        // that stays within MostAngle.
        internal static float Follow(float angle, float last)
        {
            var near = angle + 360f * Mathf.Round((last - angle) / 360f);
            return Mathf.Abs(near) <= MostAngle ? near : angle;
        }

        // The renderer's arms with a chain of our joints on each forearm: none if it has no forearm with a twist bone
        // the wrist does not hang on.
        private static Dressed Dress(SkinnedMeshRenderer renderer)
        {
            var own = renderer.sharedMesh;
            if (!own.isReadable)
            {
                Plugin.Log.LogInfo($"Forearm skin: '{own.name}' cannot be read, the forearms stay as the game binds them");
                return null;
            }
            var bones = renderer.bones;
            var binds = own.bindposes;
            if (bones.Length != binds.Length) return null;
            var d = new Dressed { Renderer = renderer, OwnBones = bones };
            var all = new List<Transform>(bones);
            foreach (var name in new[] { "left", "right" })
            {
                int elbow = Index(bones, $"rig_{name}_elbow"), twist = Index(bones, $"rig_{name}_lowerarm_twist"), hand = Index(bones, $"rig_{name}_hand");
                if (elbow < 0 || twist < 0 || hand < 0 || bones[twist].parent == null) continue;
                if (bones[hand].IsChildOf(bones[twist]))
                {
                    Plugin.Log.LogInfo($"Forearm skin: the {name} wrist hangs on its twist bone, that forearm stays as it is");
                    continue;
                }
                var elbowBind = binds[elbow].inverse;
                var twistBind = binds[twist].inverse;
                var axis = (Vector3)binds[hand].inverse.GetColumn(3) - (Vector3)elbowBind.GetColumn(3);
                if (axis.sqrMagnitude < 1e-8f) continue;
                var s = new Side
                {
                    Name = name,
                    Elbow = bones[elbow],
                    Twist = bones[twist],
                    Rest = Quaternion.Inverse(elbowBind.rotation) * twistBind.rotation,
                    Axis = (Quaternion.Inverse(twistBind.rotation) * axis).normalized,
                    Joints = new Transform[Steps - 1],
                };
                for (var j = 0; j < s.Joints.Length; j++)
                {
                    var joint = new GameObject($"ShipbreakerVR {name} forearm turn {j + 1}").transform;
                    joint.gameObject.layer = s.Twist.gameObject.layer;
                    joint.SetParent(s.Twist.parent, false);
                    joint.localPosition = s.Twist.localPosition;
                    joint.localRotation = s.Twist.localRotation;
                    joint.localScale = s.Twist.localScale;
                    s.Joints[j] = joint;
                    all.Add(joint);
                }
                d.Sides.Add(s);
            }
            if (d.Sides.Count == 0)
            {
                Plugin.Log.LogInfo($"Forearm skin: '{VrUtil.Path(renderer.transform)}' has no forearm to spread");
                return null;
            }
            d.Bones = all.ToArray();
            return d;
        }

        // A copy of `own` with our joints' bind poses (the twist bone's) and its forearms' weights spread (Spread).
        private static Mesh Copy(Dressed d, Mesh own)
        {
            if (!own.isReadable) return null;
            var bones = d.OwnBones;
            var binds = new List<Matrix4x4>(own.bindposes);
            var weights = own.boneWeights;
            var vertices = own.vertices;
            var changed = 0;
            var cut = 0;
            foreach (var s in d.Sides)
            {
                int elbow = System.Array.IndexOf(bones, s.Elbow), twist = System.Array.IndexOf(bones, s.Twist), hand = Index(bones, $"rig_{s.Name}_hand");
                if (elbow < 0 || twist < 0 || hand < 0) return null;
                var between = new int[s.Joints.Length];
                for (var j = 0; j < between.Length; j++)
                {
                    between[j] = binds.Count;
                    binds.Add(binds[twist]);
                }
                var from = (Vector3)binds[elbow].inverse.GetColumn(3);
                var to = (Vector3)binds[hand].inverse.GetColumn(3);
                changed += Spread(vertices, weights, from, to, elbow, twist, between, out var dropped);
                cut += dropped;
            }
            if (binds.Count != d.Bones.Length) return null;
            var copy = Object.Instantiate(own);
            copy.name = own.name + " (ShipbreakerVR forearms)";
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.bindposes = binds.ToArray();
            copy.boneWeights = weights;
            Plugin.Log.LogInfo($"Forearm skin: '{own.name}': {changed} vertices of {string.Join(" and ", d.Sides.ConvertAll(s => s.Name))} forearms now hang on a chain of {Steps + 1} joints from the elbow to the twist bone, spread from {SpreadFrom * 100f:0} to {SpreadTo * 100f:0} % of the forearm{(cut > 0 ? $"; {cut} of them lost a bone beyond their four" : "")}");
            return copy;
        }

        // Spreads what each vertex has on the elbow and the twist bone along the chain elbow, `between`, twist bone, by
        // where it lies along the forearm from `elbowAt` to `handAt` (the mesh's space): from SpreadFrom to SpreadTo of
        // its length from the elbow's end to the twist bone's, between two neighbours of the chain. How many vertices
        // changed; `dropped`: of those, how many had to let a bone go to keep four.
        internal static int Spread(Vector3[] vertices, BoneWeight[] weights, Vector3 elbowAt, Vector3 handAt, int elbow, int twist, int[] between, out int dropped)
        {
            dropped = 0;
            var chain = new int[between.Length + 2];
            chain[0] = elbow;
            for (var j = 0; j < between.Length; j++) chain[j + 1] = between[j];
            chain[chain.Length - 1] = twist;
            var axis = handAt - elbowAt;
            var length2 = axis.sqrMagnitude;
            if (length2 < 1e-10f) return 0;
            var changed = 0;
            var bones = new List<int>(6);
            var shares = new List<float>(6);
            for (var v = 0; v < weights.Length && v < vertices.Length; v++)
            {
                var w = weights[v];
                float onElbow = On(w, elbow), onTwist = On(w, twist);
                var sum = onElbow + onTwist;
                if (sum <= Some) continue;
                var f = Share(Vector3.Dot(vertices[v] - elbowAt, axis) / length2);
                if (f <= 0f && onTwist <= Some) continue;
                if (f >= 1f && onElbow <= Some) continue;
                var x = f * (chain.Length - 1);
                var k = Mathf.Min((int)x, chain.Length - 2);
                var a = x - k;
                bones.Clear();
                shares.Clear();
                Add(bones, shares, w.boneIndex0, w.weight0, elbow, twist);
                Add(bones, shares, w.boneIndex1, w.weight1, elbow, twist);
                Add(bones, shares, w.boneIndex2, w.weight2, elbow, twist);
                Add(bones, shares, w.boneIndex3, w.weight3, elbow, twist);
                Add(bones, shares, chain[k], sum * (1f - a), -1, -1);
                Add(bones, shares, chain[k + 1], sum * a, -1, -1);
                weights[v] = Four(bones, shares, w, out var lost);
                if (lost) dropped++;
                changed++;
            }
            return changed;
        }

        // Where along the forearm (0 elbow, 1 wrist) a vertex is, as its share of the way from the elbow's end of the
        // chain to the twist bone's.
        internal static float Share(float along) => Mathf.Clamp01((along - SpreadFrom) / (SpreadTo - SpreadFrom));

        // A bone's share, added to that bone's slot if it has one; none of the bones `skip` and `skip2`.
        private static void Add(List<int> bones, List<float> shares, int bone, float share, int skip, int skip2)
        {
            if (share <= 0f || bone == skip || bone == skip2) return;
            var at = bones.IndexOf(bone);
            if (at >= 0) shares[at] += share;
            else
            {
                bones.Add(bone);
                shares.Add(share);
            }
        }

        // The four largest, largest first, summing to one; `lost` when more than a trace had to go.
        private static BoneWeight Four(List<int> bones, List<float> shares, BoneWeight was, out bool lost)
        {
            lost = false;
            while (bones.Count > 4)
            {
                var least = 0;
                for (var i = 1; i < bones.Count; i++)
                    if (shares[i] < shares[least]) least = i;
                if (shares[least] > 0.01f) lost = true;
                bones.RemoveAt(least);
                shares.RemoveAt(least);
            }
            while (bones.Count < 4)
            {
                bones.Add(0);
                shares.Add(0f);
            }
            for (var i = 0; i < 4; i++)
                for (var j = i + 1; j < 4; j++)
                    if (shares[j] > shares[i])
                    {
                        (shares[i], shares[j]) = (shares[j], shares[i]);
                        (bones[i], bones[j]) = (bones[j], bones[i]);
                    }
            var sum = shares[0] + shares[1] + shares[2] + shares[3];
            if (sum <= 0f) return was;
            return new BoneWeight
            {
                boneIndex0 = bones[0], weight0 = shares[0] / sum,
                boneIndex1 = bones[1], weight1 = shares[1] / sum,
                boneIndex2 = bones[2], weight2 = shares[2] / sum,
                boneIndex3 = bones[3], weight3 = shares[3] / sum,
            };
        }

        private static float On(BoneWeight w, int bone) =>
            (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
            + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);

        private static int Index(Transform[] bones, string name)
        {
            for (var i = 0; i < bones.Length; i++)
                if (bones[i] != null && bones[i].name == name) return i;
            return -1;
        }

        private static int BindCount(Mesh mesh)
        {
            var id = mesh.GetInstanceID();
            if (!BindCounts.TryGetValue(id, out var count))
            {
                count = mesh.bindposes.Length;
                BindCounts[id] = count;
            }
            return count;
        }

        // Each renderer that draws our copy gets the mesh it was made from and its own bones. One that draws another
        // mesh with our joints in it (a copy of our copy another part of the mod made) waits until it is handed ours back.
        private static void GiveBack()
        {
            for (var i = Worn.Count - 1; i >= 0; i--)
            {
                var d = Worn[i];
                if (d.Renderer == null)
                {
                    Forget(d);
                    Worn.RemoveAt(i);
                    continue;
                }
                var mesh = d.Renderer.sharedMesh;
                if (mesh != null && Sources.TryGetValue(mesh, out var own))
                {
                    d.Renderer.sharedMesh = own;
                    d.Renderer.bones = d.OwnBones;
                    d.Extended = false;
                }
                else if (mesh != null && BindCount(mesh) == d.Bones.Length) continue;
                else if (d.Extended)
                {
                    d.Renderer.bones = d.OwnBones;
                    d.Extended = false;
                }
                Forget(d);
                Worn.RemoveAt(i);
            }
        }

        private static void Forget(Dressed d)
        {
            foreach (var s in d.Sides)
                foreach (var joint in s.Joints)
                    if (joint != null) Object.Destroy(joint.gameObject);
        }

        // Our joints stay where a renderer still draws a mesh that hangs on them (waiting in GiveBack).
        private static void Release()
        {
            GiveBack();
            Worn.Clear();
            foreach (var copy in Sources.Keys)
                if (copy != null) Object.Destroy(copy);
            Copies.Clear();
            Sources.Clear();
            BindCounts.Clear();
        }
    }
}
