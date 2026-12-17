using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.PlayerModels;

/// <summary>One node (one bone, one group) of the glTF scene, in glTF space: right-handed, Y up, the character facing +Z.</summary>
public sealed class GlbNode
{
    public GlbNode(string name, int parent, float[] translation, float[] rotation, float[] scale)
    {
        Name = name;
        Parent = parent;
        Translation = translation;
        Rotation = rotation;
        Scale = scale;
    }

    public string Name { get; }

    /// <summary>The index of the parent node, -1 for a root.</summary>
    public int Parent { get; }

    /// <summary>x, y, z.</summary>
    public float[] Translation { get; }

    /// <summary>The quaternion x, y, z, w.</summary>
    public float[] Rotation { get; }

    public float[] Scale { get; }
}

/// <summary>An animation of the file (an emote): its name, how long it runs and how many channels it has. The keyframes are read when the clip is played (<see cref="GlbDocument" />).</summary>
public sealed class GlbClip
{
    public GlbClip(string name, float duration, int channelCount)
    {
        Name = name;
        Duration = duration;
        ChannelCount = channelCount;
    }

    public string Name { get; }

    public float Duration { get; }

    public int ChannelCount { get; }
}

/// <summary>The material of a part of the mesh: three image indices (-1 when it has none) and the factors.</summary>
public sealed class GlbMaterial
{
    public string Name { get; internal set; } = "";

    /// <summary>The image of the base colour, of the normal map and of the metallic-roughness map; -1 when the material has none.</summary>
    public int BaseColorImage { get; internal set; } = -1;

    public int NormalImage { get; internal set; } = -1;

    public int MetallicRoughnessImage { get; internal set; } = -1;

    public float[] BaseColorFactor { get; internal set; } = [1f, 1f, 1f, 1f];

    public float MetallicFactor { get; internal set; } = 1f;

    public float RoughnessFactor { get; internal set; } = 1f;

    public bool DoubleSided { get; internal set; }
}

/// <summary>A run of <see cref="GlbModel.Indices" /> (whole triangles) drawn with one material: what one primitive of the file becomes.</summary>
public sealed class GlbSubMesh
{
    public GlbSubMesh(int indexStart, int indexCount, int material)
    {
        IndexStart = indexStart;
        IndexCount = indexCount;
        Material = material;
    }

    public int IndexStart { get; }

    public int IndexCount { get; }

    /// <summary>An index of <see cref="GlbModel.Materials" />.</summary>
    public int Material { get; }
}

/// <summary>
/// The skinned model of a GLB file for the custom player models (docs/coop/PLAYER_MODELS.md), as plain arrays in glTF space: the skeleton (nodes and the skin's joints with their inverse bind matrices), the mesh
/// (positions, normals, texture coordinates, four joints and four weights per vertex, triangle indices), the materials (three image indices and the factors each) and the list of clips. One mesh is read; each of its
/// primitives (what the exporter makes of each material of one character) becomes a <see cref="GlbSubMesh" /> of the one vertex list. Everything the game needs to build is here; <see cref="GlbSpace" /> turns it into the game's space.
/// </summary>
public sealed class GlbModel
{
    private GlbModel(GlbDocument document)
    {
        Document = document;
    }

    public GlbDocument Document { get; }

    public IReadOnlyList<GlbNode> Nodes { get; private set; } = Array.Empty<GlbNode>();

    /// <summary>The nodes at the root of the scene.</summary>
    public IReadOnlyList<int> RootNodes { get; private set; } = Array.Empty<int>();

    /// <summary>The node that carries the mesh.</summary>
    public int MeshNode { get; private set; } = -1;

    /// <summary>The node of every joint of the skin, in the order that JOINTS_0 counts them.</summary>
    public int[] SkinJoints { get; private set; } = Array.Empty<int>();

    /// <summary>16 floats per joint (column-major, glTF space); the identity when the file has none.</summary>
    public float[] InverseBindMatrices { get; private set; } = Array.Empty<float>();

    public float[] Positions { get; private set; } = Array.Empty<float>();

    /// <summary>Empty when the file has no normals.</summary>
    public float[] Normals { get; private set; } = Array.Empty<float>();

    /// <summary>Empty when the file has no texture coordinates; the origin is the top left corner of the image.</summary>
    public float[] Uvs { get; private set; } = Array.Empty<float>();

    /// <summary>Four joint indices (into <see cref="SkinJoints" />) per vertex.</summary>
    public ushort[] Joints { get; private set; } = Array.Empty<ushort>();

    /// <summary>Four weights per vertex.</summary>
    public float[] Weights { get; private set; } = Array.Empty<float>();

    public int[] Indices { get; private set; } = Array.Empty<int>();

    public int VertexCount => Positions.Length / 3;

    public int TriangleCount => Indices.Length / 3;

    /// <summary>The materials of the mesh, at least one (a plain one when the file has none); the first is the one of the first primitive.</summary>
    public IReadOnlyList<GlbMaterial> Materials { get; private set; } = [new GlbMaterial()];

    /// <summary>One per primitive of the mesh, in the order of the file.</summary>
    public IReadOnlyList<GlbSubMesh> SubMeshes { get; private set; } = Array.Empty<GlbSubMesh>();

    /// <summary>The image of the base colour, of the normal map and of the metallic-roughness map of the first material; -1 when it has none.</summary>
    public int BaseColorImage => Materials[0].BaseColorImage;

    public int NormalImage => Materials[0].NormalImage;

    public int MetallicRoughnessImage => Materials[0].MetallicRoughnessImage;

    public float[] BaseColorFactor => Materials[0].BaseColorFactor;

    public float MetallicFactor => Materials[0].MetallicFactor;

    public float RoughnessFactor => Materials[0].RoughnessFactor;

    public bool DoubleSided => Materials[0].DoubleSided;

    public IReadOnlyList<GlbClip> Clips { get; private set; } = Array.Empty<GlbClip>();

    /// <summary>The lowest and the highest point of the mesh, in glTF space: x, y, z of each.</summary>
    public float[] BoundsMin { get; private set; } = new float[3];

    public float[] BoundsMax { get; private set; } = new float[3];

    public static GlbModel Read(GlbDocument document)
    {
        GlbModel model = new(document);
        model.ReadNodes();
        model.ReadSkinAndMesh();
        model.ReadClips();
        return model;
    }

    /// <summary>The index of the first node with this name, -1 when there is none.</summary>
    public int FindNode(string name)
    {
        for (int i = 0; i < Nodes.Count; i++)
        {
            if (Nodes[i].Name == name)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>The index of the clip with this name in <see cref="Clips" />, -1 when there is none.</summary>
    public int FindClip(string name)
    {
        for (int i = 0; i < Clips.Count; i++)
        {
            if (Clips[i].Name == name)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// All the keys of the clip <paramref name="clipIndex" /> (an index of <see cref="Clips" />): one track for the rotation and one for the translation of every node that it moves; scale and weights are
    /// skipped. Read when an emote is played for the first time (the 134 tracks of one clip of the first model are about 0.7 MB of numbers). Throws <see cref="GlbException" /> for a clip that cannot be read.
    /// </summary>
    public GlbClipData ReadClipData(int clipIndex)
    {
        JArray animations = Document.Array("animations");
        if (clipIndex < 0 || clipIndex >= animations.Count)
        {
            throw new GlbException($"the animation {clipIndex} does not exist");
        }
        JToken animation = animations[clipIndex];
        JArray samplers = animation["samplers"] as JArray ?? new JArray();
        JArray channels = animation["channels"] as JArray ?? new JArray();
        List<GlbTrack> tracks = new(channels.Count);
        float duration = 0f;
        foreach (JToken channel in channels)
        {
            int? samplerIndex = (int?)channel["sampler"];
            int? node = (int?)channel["target"]?["node"];
            string? path = (string?)channel["target"]?["path"];
            if (samplerIndex == null || node == null || path == null || samplerIndex < 0 || samplerIndex >= samplers.Count)
            {
                continue;
            }
            bool rotation = path == "rotation";
            if (!rotation && path != "translation")
            {
                continue;
            }
            if (node < 0 || node >= Nodes.Count)
            {
                continue;
            }
            JToken sampler = samplers[samplerIndex.Value];
            string interpolation = (string?)sampler["interpolation"] ?? "LINEAR";
            if (interpolation == "CUBICSPLINE")
            {
                throw new GlbException($"the animation {clipIndex} uses cubic spline interpolation, which is not supported");
            }
            int? input = (int?)sampler["input"];
            int? output = (int?)sampler["output"];
            if (input == null || output == null)
            {
                continue;
            }
            float[] times = Document.ReadFloats(input.Value);
            float[] values = Document.ReadFloats(output.Value);
            int components = rotation ? 4 : 3;
            if (values.Length < times.Length * components)
            {
                throw new GlbException($"the animation {clipIndex} has {times.Length} keys but only {values.Length} values for the node {node}");
            }
            tracks.Add(new GlbTrack(node.Value, rotation, times, values, interpolation == "STEP"));
            if (times.Length > 0)
            {
                duration = Math.Max(duration, times[times.Length - 1]);
            }
        }
        string name = (string?)animation["name"] ?? $"Animation {clipIndex}";
        return new GlbClipData(name, duration, tracks, Nodes.Count);
    }

    private void ReadNodes()
    {
        JArray nodes = Document.Array("nodes");
        int[] parents = Enumerable.Repeat(-1, nodes.Count).ToArray();
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i]["children"] is JArray children)
            {
                foreach (JToken child in children)
                {
                    int index = (int)child;
                    if (index < 0 || index >= nodes.Count)
                    {
                        throw new GlbException($"node {i} has a child {index} that does not exist");
                    }
                    parents[index] = i;
                }
            }
        }
        List<GlbNode> list = new(nodes.Count);
        for (int i = 0; i < nodes.Count; i++)
        {
            JToken node = nodes[i];
            if (node["matrix"] != null)
            {
                throw new GlbException($"node {i} is given as a matrix, which the reader does not support (the skeleton uses translation and rotation)");
            }
            list.Add(new GlbNode((string?)node["name"] ?? $"node{i}", parents[i], FloatsOf(node["translation"], 3, 0f), FloatsOf(node["rotation"], 4, 0f, 0f, 0f, 1f), FloatsOf(node["scale"], 3, 1f)));
        }
        Nodes = list;

        JArray scenes = Document.Array("scenes");
        int scene = (int?)Document.Json["scene"] ?? 0;
        List<int> roots = [];
        if (scene >= 0 && scene < scenes.Count && scenes[scene]["nodes"] is JArray sceneNodes)
        {
            roots.AddRange(sceneNodes.Select(token => (int)token));
        }
        else
        {
            roots.AddRange(Enumerable.Range(0, list.Count).Where(i => parents[i] < 0));
        }
        RootNodes = roots;
    }

    private void ReadSkinAndMesh()
    {
        JArray nodes = Document.Array("nodes");
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i]["mesh"] != null && nodes[i]["skin"] != null)
            {
                MeshNode = i;
                break;
            }
        }
        if (MeshNode < 0)
        {
            throw new GlbException("the file has no skinned mesh (a node with a mesh and a skin)");
        }

        JToken meshNode = nodes[MeshNode];
        JToken skin = Document.Array("skins")[(int)meshNode["skin"]!];
        SkinJoints = ((JArray)skin["joints"]!).Select(token => (int)token).ToArray();
        int? matrices = (int?)skin["inverseBindMatrices"];
        if (matrices != null)
        {
            InverseBindMatrices = Document.ReadFloats(matrices.Value);
            if (InverseBindMatrices.Length != SkinJoints.Length * 16)
            {
                throw new GlbException($"the skin has {SkinJoints.Length} joints and {InverseBindMatrices.Length / 16} inverse bind matrices");
            }
        }
        else
        {
            InverseBindMatrices = new float[SkinJoints.Length * 16];
            for (int joint = 0; joint < SkinJoints.Length; joint++)
            {
                InverseBindMatrices[joint * 16] = InverseBindMatrices[joint * 16 + 5] = InverseBindMatrices[joint * 16 + 10] = InverseBindMatrices[joint * 16 + 15] = 1f;
            }
        }

        JToken mesh = Document.Array("meshes")[(int)meshNode["mesh"]!];
        JArray primitives = (JArray)mesh["primitives"]!;
        if (primitives.Count == 0)
        {
            throw new GlbException("the mesh has no primitive");
        }

        // every primitive is read on its own, then they are put one after the other into one vertex list
        List<(float[] Positions, float[] Normals, float[] Uvs, ushort[] Joints, float[] Weights, int[] Indices)> parts = new(primitives.Count);
        for (int p = 0; p < primitives.Count; p++)
        {
            JToken primitive = primitives[p];
            string which = primitives.Count == 1 ? "the mesh" : $"primitive {p} of the mesh";
            int mode = (int?)primitive["mode"] ?? 4;
            if (mode != 4)
            {
                throw new GlbException($"{which} is drawn in mode {mode}; only triangles (4) are supported");
            }
            JToken attributes = primitive["attributes"]!;
            float[] positions = Document.ReadFloats(Required(attributes, "POSITION"));
            float[] normals = attributes["NORMAL"] != null ? Document.ReadFloats((int)attributes["NORMAL"]!) : Array.Empty<float>();
            float[] uvs = attributes["TEXCOORD_0"] != null ? Document.ReadFloats((int)attributes["TEXCOORD_0"]!) : Array.Empty<float>();
            ushort[] joints = Document.ReadJoints(Required(attributes, "JOINTS_0"));
            float[] weights = Document.ReadFloats(Required(attributes, "WEIGHTS_0"));
            int vertices = positions.Length / 3;
            if (joints.Length != vertices * 4 || weights.Length != vertices * 4 || (normals.Length != 0 && normals.Length != vertices * 3) || (uvs.Length != 0 && uvs.Length != vertices * 2))
            {
                throw new GlbException($"the vertex attributes of {which} do not have the same count");
            }
            int[] indices = primitive["indices"] != null ? Document.ReadIndices((int)primitive["indices"]!) : Enumerable.Range(0, vertices).ToArray();
            if (indices.Length % 3 != 0 || indices.Any(index => index < 0 || index >= vertices))
            {
                throw new GlbException($"the triangle indices of {which} are not valid");
            }
            parts.Add((positions, normals, uvs, joints, weights, indices));
        }

        bool allNormals = parts.All(part => part.Normals.Length > 0);
        bool anyUvs = parts.Any(part => part.Uvs.Length > 0);
        int vertexCount = parts.Sum(part => part.Positions.Length / 3);
        Positions = new float[vertexCount * 3];
        Normals = allNormals ? new float[vertexCount * 3] : Array.Empty<float>();
        Uvs = anyUvs ? new float[vertexCount * 2] : Array.Empty<float>();
        Joints = new ushort[vertexCount * 4];
        Weights = new float[vertexCount * 4];
        Indices = new int[parts.Sum(part => part.Indices.Length)];
        List<GlbSubMesh> subMeshes = new(parts.Count);
        List<GlbMaterial> materials = [];
        Dictionary<int, int> materialOfFile = new();
        int firstVertex = 0;
        int firstIndex = 0;
        for (int p = 0; p < parts.Count; p++)
        {
            var part = parts[p];
            int vertices = part.Positions.Length / 3;
            Array.Copy(part.Positions, 0, Positions, firstVertex * 3, part.Positions.Length);
            if (allNormals)
            {
                Array.Copy(part.Normals, 0, Normals, firstVertex * 3, part.Normals.Length);
            }
            if (part.Uvs.Length > 0)
            {
                Array.Copy(part.Uvs, 0, Uvs, firstVertex * 2, part.Uvs.Length);
            }
            Array.Copy(part.Joints, 0, Joints, firstVertex * 4, part.Joints.Length);
            Array.Copy(part.Weights, 0, Weights, firstVertex * 4, part.Weights.Length);
            for (int i = 0; i < part.Indices.Length; i++)
            {
                Indices[firstIndex + i] = part.Indices[i] + firstVertex;
            }

            int fileMaterial = (int?)primitives[p]["material"] ?? -1;
            if (!materialOfFile.TryGetValue(fileMaterial, out int material))
            {
                material = materials.Count;
                materials.Add(ReadMaterial(fileMaterial));
                materialOfFile[fileMaterial] = material;
            }
            subMeshes.Add(new GlbSubMesh(firstIndex, part.Indices.Length, material));
            firstVertex += vertices;
            firstIndex += part.Indices.Length;
        }
        SubMeshes = subMeshes;
        Materials = materials;
        foreach (ushort joint in Joints)
        {
            if (joint >= SkinJoints.Length)
            {
                throw new GlbException($"a vertex uses joint {joint} and the skin has {SkinJoints.Length}");
            }
        }
        int vertexTotal = vertexCount;

        BoundsMin = [float.MaxValue, float.MaxValue, float.MaxValue];
        BoundsMax = [float.MinValue, float.MinValue, float.MinValue];
        for (int i = 0; i < vertexTotal; i++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                float value = Positions[i * 3 + axis];
                BoundsMin[axis] = Math.Min(BoundsMin[axis], value);
                BoundsMax[axis] = Math.Max(BoundsMax[axis], value);
            }
        }
    }

    /// <summary>The material <paramref name="index" /> of the file; a plain one for -1 (a primitive without a material).</summary>
    private GlbMaterial ReadMaterial(int index)
    {
        GlbMaterial result = new();
        if (index < 0)
        {
            return result;
        }
        JArray materials = Document.Array("materials");
        if (index >= materials.Count)
        {
            throw new GlbException($"material {index} does not exist");
        }
        JToken material = materials[index];
        result.Name = (string?)material["name"] ?? $"material{index}";
        result.DoubleSided = (bool?)material["doubleSided"] ?? false;
        JToken? pbr = material["pbrMetallicRoughness"];
        if (pbr != null)
        {
            result.BaseColorFactor = pbr["baseColorFactor"] != null ? FloatsOf(pbr["baseColorFactor"], 4, 1f, 1f, 1f, 1f) : result.BaseColorFactor;
            result.MetallicFactor = (float?)pbr["metallicFactor"] ?? 1f;
            result.RoughnessFactor = (float?)pbr["roughnessFactor"] ?? 1f;
            result.BaseColorImage = ImageOf(pbr["baseColorTexture"]);
            result.MetallicRoughnessImage = ImageOf(pbr["metallicRoughnessTexture"]);
        }
        result.NormalImage = ImageOf(material["normalTexture"]);
        return result;
    }

    private int ImageOf(JToken? textureInfo)
    {
        int? textureIndex = (int?)textureInfo?["index"];
        if (textureIndex == null)
        {
            return -1;
        }
        JArray textures = Document.Array("textures");
        if (textureIndex < 0 || textureIndex >= textures.Count)
        {
            throw new GlbException($"texture {textureIndex} does not exist");
        }
        return (int?)textures[textureIndex.Value]["source"] ?? -1;
    }

    private void ReadClips()
    {
        JArray animations = Document.Array("animations");
        List<GlbClip> clips = new(animations.Count);
        for (int i = 0; i < animations.Count; i++)
        {
            JToken animation = animations[i];
            float duration = 0f;
            if (animation["samplers"] is JArray samplers)
            {
                foreach (JToken sampler in samplers)
                {
                    int? input = (int?)sampler["input"];
                    float[]? max = input != null ? Document.GetAccessor(input.Value).Max : null;
                    if (max is { Length: > 0 })
                    {
                        duration = Math.Max(duration, max[0]);
                    }
                }
            }
            clips.Add(new GlbClip((string?)animation["name"] ?? $"Animation {i}", duration, (animation["channels"] as JArray)?.Count ?? 0));
        }
        Clips = clips;
    }

    private static int Required(JToken attributes, string name)
    {
        int? accessor = (int?)attributes[name];
        return accessor ?? throw new GlbException($"the mesh has no {name}");
    }

    private static float[] FloatsOf(JToken? token, int length, params float[] defaults)
    {
        float[] values = new float[length];
        for (int i = 0; i < length; i++)
        {
            values[i] = defaults.Length == 1 ? defaults[0] : defaults.Length > i ? defaults[i] : 0f;
        }
        if (token is JArray array)
        {
            for (int i = 0; i < length && i < array.Count; i++)
            {
                values[i] = (float)array[i];
            }
        }
        return values;
    }
}
