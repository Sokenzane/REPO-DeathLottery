using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using static System.Math;
using Object = UnityEngine.Object;

namespace DeathLottery
{
    // One copy per round. The only geometry added to a head is visual.
    internal sealed class CorpseModel : IDisposable
    {
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly Texture2D texture;
        readonly Material enamel, paper;
        internal readonly AudioClip Chomp, Honk, Squeak;

        static BinaryReader Open(string part)
        {
            var stream = typeof(Plugin).Assembly.GetManifestResourceStream("DeathLottery.corpse_" + part + ".bin.gz");
            return new BinaryReader(new GZipStream(stream, CompressionMode.Decompress));
        }

        internal CorpseModel()
        {
            using var atlas = Open("atlas");
            using var r = Open("mesh");
            if (Encoding.ASCII.GetString(atlas.ReadBytes(4)) != "BMA1" || atlas.ReadInt32() != 512 ||
                Encoding.ASCII.GetString(r.ReadBytes(4)) != "BMV1") throw new InvalidDataException("Corpse art");
            var rgb = new Color32[512*512];
            for (int i = 0; i < rgb.Length; i++)
                rgb[i] = new Color32(atlas.ReadByte(), atlas.ReadByte(), atlas.ReadByte(), 255);
            texture = new Texture2D(512, 512, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear };
            texture.SetPixels32(rgb);
            texture.Apply(true, true);
            // Use the game's built-in lit shader even if the build stripped the shader by name.
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.SetActive(false);
            enamel = new Material(cube.GetComponent<Renderer>().sharedMaterial.shader) { mainTexture = texture };
            Object.Destroy(cube);
            paper = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default") ?? enamel.shader);
            int nodes = r.ReadInt32();
            for (int g = 0; g < nodes; g++)
            {
                string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                int n = r.ReadInt32(), count = r.ReadInt32();
                var pos = new Vector3[n];
                var norms = new Vector3[n];
                var uv = new Vector2[n];
                var tris = new int[count];
                Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int j = 0; j < n; j++)
                {
                    pos[j] = V();
                    norms[j] = V();
                    uv[j] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                for (int j = 0; j < count; j++) tris[j] = r.ReadInt32();
                var mesh = new Mesh { name = name, vertices = pos, normals = norms, uv = uv, triangles = tris };
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                meshes.Add(name, mesh);
            }
            Chomp = Music.Clip("Chomp", 5260, (t,n) => {
                double x = t < .093 ? t : t - .093;
                return (.29*n + .48*Sin(3300*x - 9900*x*x))*Exp(-40*x);
            });
            Honk = Music.Clip("Honk", 7730, (t,n) => {
                double a = 1920*t + 5*Sin(23*t);
                return Min(1,t*42)*(.3*Sin(a + .72*Sin(2*a))+.15*Sin(2*a));
            });
            Squeak = Music.Clip("Squeak", 11300, (t,n) =>
                .39*Sin(6500*t - 5500*t*t + .35*Sin(81*t))*Min(1,t*32)*Exp(-4*t));
        }

        internal Transform Part(string name, Transform root, Vector3 pivot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = meshes[name];
            go.AddComponent<MeshRenderer>().sharedMaterial = enamel;
            return go.transform;
        }

        internal void Burst(GameObject source)
        {
            var ps = source.GetComponent<ParticleSystem>();
            if (!ps)
            {
                ps = source.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = .85f;
                main.startLifetime = .72f;
                main.startSize3D = true;
                main.startSizeX = .045f;
                main.startSizeY = .019f;
                main.startSizeZ = .01f;
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.enabled = false;
                source.GetComponent<ParticleSystemRenderer>().sharedMaterial = paper;
            }
            ps.Play();
            var colors = new[] { 0xFFD449, 0xFF3655, 0x4FFFD2, 0xFFF9D1 };
            for (int j = 0; j < 42; j++)
            {
                var velocity = Quaternion.Euler(0, j * 137.5f, 0) * new Vector3(0, 1.6f + .27f*(j%7), .65f + .3f*(j%5));
                ps.Emit(new ParticleSystem.EmitParams { position = source.transform.position, velocity = velocity,
                    startColor = Disc.Ink(colors[j%4]), rotation = j*37, angularVelocity = 480 - j*23 }, 1);
            }
        }

        public void Dispose()
        {
            foreach (var mesh in meshes.Values) Object.Destroy(mesh);
            foreach (var obj in new Object[] { texture, enamel, paper, Chomp, Honk, Squeak }) Object.Destroy(obj);
        }
    }
}
