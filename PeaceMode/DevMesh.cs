#if DEVTOOLS
using System.IO;
using System.Text;
using UnityEngine;

namespace MiSidePeaceMode
{
    // dev: `meshdump <session> <name>`: every mesh she is drawn with, as it is this moment (world positions and normals), and her
    // joints. Read by _claude_build/clear.py: how deep a hand is in her face or her body.
    public partial class PeaceDirector
    {
        public void DevMeshDump(string arg)
        {
            var sp = arg.Split(' ', 2);
            var dir = Path.Combine(BepInEx.Paths.GameRootPath, "MiSide-KR-PeaceMode", "dev_output", "_claude_build", "mesh", sp[0]);
            Directory.CreateDirectory(dir);
            var root = skin != null && skin.Root != null ? skin.Root.transform : mitaBody;
            using var w = new BinaryWriter(File.Create(Path.Combine(dir, sp[1] + ".bin")));
            int n = 0;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (r == null || !r.enabled || r.sharedMesh == null) continue;
                var m = new Mesh();
                r.BakeMesh(m, true);
                var v = m.vertices; var nn = m.normals; var mx = r.transform.localToWorldMatrix;
                var tr = m.triangles;
                w.Write((byte)1); Put(w, r.name); w.Write(v.Length); w.Write(tr.Length);
                for (int i = 0; i < v.Length; i++)
                {
                    var p = mx.MultiplyPoint3x4(v[i]); var q = nn.Length == v.Length ? mx.MultiplyVector(nn[i]).normalized : Vector3.zero;
                    w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(q.x); w.Write(q.y); w.Write(q.z);
                }
                for (int i = 0; i < tr.Length; i++) w.Write(tr[i]);
                Object.Destroy(m); n++;
            }
            foreach (var t in mitaBody.GetComponentsInChildren<Transform>(true))
            {
                if (skin != null && skin.Root != null && t.IsChildOf(skin.Root.transform)) continue;
                w.Write((byte)2); Put(w, t.name); var p = t.position; var u = t.rotation;
                w.Write(p.x); w.Write(p.y); w.Write(p.z); w.Write(u.x); w.Write(u.y); w.Write(u.z); w.Write(u.w);
            }
            w.Write((byte)0);
            Plugin.Log.LogInfo($"[dev] meshdump {arg}: {n} meshes");
        }
        static void Put(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s); w.Write(b.Length); w.Write(b); }
    }
}
#endif
