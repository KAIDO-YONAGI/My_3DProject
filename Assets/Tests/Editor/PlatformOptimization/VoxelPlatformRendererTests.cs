using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class VoxelPlatformRendererTests
{
    private GameObject root;
    private Component surface;
    private Type surfaceType;
    private Type destructionType;
    private Material material;
    private readonly List<Mesh> bakedMeshes = new List<Mesh>();
    private readonly List<UnityEngine.Object> serviceObjects = new List<UnityEngine.Object>();
    private Component destruction;
    private ScriptableObject registerEvent;
    // 重复清理断言取的运行时类型与方法。
    private MethodInfo runtimeClearMethod;
    private object runtimeClearTarget;
    private const int PlatformId = 73;

    [SetUp]
    public void SetUp()
    {
        surfaceType = Type.GetType("Core.Scripts.VoxelPlatform.VoxelPlatformRenderer, Assembly-CSharp");
        Assert.That(surfaceType, Is.Not.Null, "平台需要可刷新外表面的渲染组件。");
        destructionType = Type.GetType(
            "Core.Scripts.VoxelPlatform.Destruction.VoxelPlatformDestruction, Assembly-CSharp");
        Assert.That(destructionType, Is.Not.Null, "平台破坏入口需要可用。");
        root = new GameObject("Platform");
        material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        surface = root.AddComponent(surfaceType);
    }

    [TearDown]
    public void TearDown()
    {
        if (root) UnityEngine.Object.DestroyImmediate(root);
        foreach (var mesh in bakedMeshes)
            if (mesh && !AssetDatabase.Contains(mesh)) UnityEngine.Object.DestroyImmediate(mesh);
        bakedMeshes.Clear();
        if (material) UnityEngine.Object.DestroyImmediate(material);
        for (int index = serviceObjects.Count - 1; index >= 0; index--)
            if (serviceObjects[index]) UnityEngine.Object.DestroyImmediate(serviceObjects[index]);
        serviceObjects.Clear();
        destruction = null;
        registerEvent = null;
    }

    [TestCase(0)]
    [TestCase(90)]
    [TestCase(180)]
    [TestCase(270)]
    public void TouchingCubesRemoveBothInternalFaces(int rotation)
    {
        AddCube(Vector3.zero);
        AddCube(Vector3.right).transform.localRotation = Quaternion.Euler(0, rotation, 0);
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(20));
    }

    [TestCase(1.01f)]
    [TestCase(0.99f)]
    public void GapsAndOverlapsKeepCompleteFaces(float spacing)
    {
        AddCube(Vector3.zero);
        AddCube(Vector3.right * spacing);
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(24));
    }

    [Test]
    public void DifferentHeightsKeepExposedSides()
    {
        AddCube(Vector3.zero);
        AddCube(new Vector3(1, 6.9f, 0));
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(24));
    }

    [Test]
    public void VerticallyTouchingCubesRemoveBothInternalFaces()
    {
        AddCube(Vector3.zero);
        AddCube(Vector3.up);
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(20));
    }

    [Test]
    public void RemovingAndRestoringCubeRestoresItsNeighborsFace()
    {
        AddCube(new Vector3(7, 0, 0));
        var removed = AddCube(new Vector3(8, 0, 0));
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(20));
        removed.SetActive(false);
        InvokeRuntime("RefreshChangedBlocks");
        Assert.That(Triangles(), Is.EqualTo(12));
        removed.SetActive(true);
        InvokeRuntime("RefreshChangedBlocks");
        Assert.That(Triangles(), Is.EqualTo(20));
    }

    [Test]
    public void MovingCubeAcrossChunkBoundaryRestoresBothSurfaces()
    {
        AddCube(new Vector3(7, 0, 0));
        var moved = AddCube(new Vector3(8, 0, 0));
        Invoke("Rebuild");
        moved.transform.localPosition += Vector3.right;
        InvokeRuntime("RefreshChangedBlocks");
        Assert.That(Triangles(), Is.EqualTo(24));
    }

    [Test]
    public void DestroyingCubeRestoresItsNeighborsFace()
    {
        AddCube(new Vector3(7, 0, 0));
        var removed = AddCube(new Vector3(8, 0, 0));
        Invoke("Rebuild");
        UnityEngine.Object.DestroyImmediate(removed);
        InvokeRuntime("RefreshChangedBlocks");
        Assert.That(Triangles(), Is.EqualTo(12));
    }

    [Test]
    public void DisabledRendererStopsOccludingAndDisablingSurfaceRestoresSources()
    {
        var first = AddCube(Vector3.zero).GetComponent<MeshRenderer>();
        var second = AddCube(Vector3.right).GetComponent<MeshRenderer>();
        Invoke("Rebuild");
        Assert.That(first.forceRenderingOff, Is.True);
        second.enabled = false;
        InvokeRuntime("RefreshChangedBlocks");
        Assert.That(Triangles(), Is.EqualTo(12));
        ((Behaviour)surface).enabled = false;
        Assert.That(first.forceRenderingOff, Is.False);
        Assert.That(second.enabled, Is.False);
        Assert.That(root.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(2));
    }

    [Test]
    public void RebuildPreservesSourceMeshesAndIgnoresFragments()
    {
        var intact = AddCube(Vector3.zero);
        Mesh original = intact.GetComponent<MeshFilter>().sharedMesh;
        var fragments = AddCube(Vector3.right);
        fragments.name = "Fragments";
        Invoke("Rebuild");
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(12));
        Assert.That(original.triangles.Length, Is.EqualTo(36));
        Assert.That(intact.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(original));
        Assert.That(fragments.GetComponent<MeshRenderer>().forceRenderingOff, Is.False);
        Assert.That(intact.GetComponent<BoxCollider>().enabled, Is.True);
    }

    [Test]
    public void RuntimePlatformPrefabUsesMergedDataAndAuthoringPrefabRetainsFragments()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Core/Prefabs/MinecraftClassic/Platform_Circle_R25.prefab");
        Assert.That(prefab, Is.Not.Null);
        Assert.That(prefab.GetComponent(surfaceType), Is.Not.Null);
        var intact = prefab.GetComponentsInChildren<MeshFilter>(true)
            .Where(IsIntactFilter).ToArray();
        Assert.That(intact.Length, Is.EqualTo(0));
        Assert.That(prefab.transform.Find("CenterDisk"), Is.Null);
        Assert.That(prefab.transform.Find("OuterDisk"), Is.Null);
        Assert.That(prefab.transform.Find("CombinedSurface"), Is.Not.Null);
        var collision = prefab.transform.Find("CombinedCollision");
        Assert.That(collision, Is.Not.Null);
        Assert.That(collision.GetComponentsInChildren<MeshCollider>(true).Length, Is.GreaterThan(0));

        var authoring = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Core/Prefabs/MinecraftClassic/Platform_Circle_R25_Authoring.prefab");
        Assert.That(authoring, Is.Not.Null);
        var authoringIntact = authoring.GetComponentsInChildren<MeshFilter>(true)
            .Where(IsIntactFilter).ToArray();
        Assert.That(authoringIntact.Length, Is.GreaterThan(0));
        foreach (var filter in authoringIntact)
        {
            Assert.That(filter.GetComponent<BoxCollider>().enabled, Is.True);
            Assert.That(filter.sharedMesh.triangles.Length, Is.EqualTo(36));
            var fragments = filter.transform.parent.Find("Fragments");
            Assert.That(fragments, Is.Not.Null);
            Assert.That(fragments.gameObject.activeSelf, Is.False);
            Assert.That(fragments.GetComponentsInChildren<MeshCollider>(true)
                .All(IsConvexCollider), Is.True);
        }
    }

    [Test]
    public void BakedSurfacesAreGroupedAndReusedAcrossActivationAndDestruction()
    {
        AddCube(new Vector3(7, 0, 0));
        AddCube(new Vector3(8, 0, 0));
        bakedMeshes.AddRange(BakePlatform());
        var group = root.transform.Find("CombinedSurface");
        Assert.That(group, Is.Not.Null);
        Assert.That(group.gameObject.activeSelf, Is.False);
        Assert.That(root.transform.Find("CombinedCollision"), Is.Not.Null);
        var original = group.GetComponentsInChildren<MeshFilter>(true)
            .Select(SharedMeshOf).ToArray();

        Invoke("UseBakedSurface");
        Assert.That(Triangles(), Is.EqualTo(20));
        CollectionAssert.AreEquivalent(original, group.GetComponentsInChildren<MeshFilter>()
            .Select(SharedMeshOf).ToArray());
        Assert.That((bool)surfaceType.GetMethod("SetBlockActive").Invoke(surface,
            new object[] { new Vector3(8, 0, 0), false }), Is.True);
        Assert.That(Triangles(), Is.EqualTo(12));
        Assert.That((int)surfaceType.GetProperty("CollisionColliderCount").GetValue(surface), Is.EqualTo(1));
        Assert.That((bool)surfaceType.GetMethod("SetBlockActive").Invoke(surface,
            new object[] { new Vector3(8, 0, 0), true }), Is.True);
        Assert.That(Triangles(), Is.EqualTo(20));
        Assert.That((int)surfaceType.GetProperty("CollisionColliderCount").GetValue(surface), Is.EqualTo(2));
        ((Behaviour)surface).enabled = false;
        Assert.That(original.All(IsMeshPresent), Is.True);
        Assert.That(group.gameObject.activeSelf, Is.False);
        Invoke("UseBakedSurface");
        Assert.That(Triangles(), Is.EqualTo(20));
        CollectionAssert.AreEquivalent(original, group.GetComponentsInChildren<MeshFilter>()
            .Select(SharedMeshOf).ToArray());
    }

    [Test]
    public void BakedBlockDataDoesNotRetainSourceComponents()
    {
        var bakedBlockType = surfaceType.GetField("bakedBlocks", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .FieldType.GetGenericArguments()[0];
        Assert.That(bakedBlockType, Is.Not.Null, "烘焙方块数据应使用独立的轻量类型。");
        Assert.That(bakedBlockType.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Any(IsComponentField), Is.False);
    }

    [Test]
    public void BakeCreatesOneMergedCollisionPerSpatialChunk()
    {
        AddCube(Vector3.zero);
        AddCube(Vector3.right);
        bakedMeshes.AddRange(BakePlatform());

        var collisionRoot = root.transform.Find("CombinedCollision");
        Assert.That(collisionRoot, Is.Not.Null);
        Assert.That(collisionRoot.GetComponentsInChildren<MeshCollider>(true).Length, Is.EqualTo(1));
        Assert.That(collisionRoot.GetComponentsInChildren<BoxCollider>(true).Length, Is.EqualTo(0));
    }

    [Test]
    public void EditableRegionSurvivesBakeAndReloadWithoutEnteringMergedGeometry()
    {
        var included = AddCube(Vector3.zero);
        var editable = AddEditableRegion(Vector3.right);
        var intact = editable.GetComponentInChildren<MeshRenderer>();
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(12));
        Assert.That(intact.forceRenderingOff, Is.False);

        bakedMeshes.AddRange(BakePlatform());
        Assert.That(BakedBlockCount(), Is.EqualTo(1));
        Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
        baker.GetMethod("StripSourceHierarchy").Invoke(null, new object[] { surface });
        Assert.That(included == null, Is.True);
        Assert.That(editable, Is.Not.Null);
        Assert.That(intact.forceRenderingOff, Is.False);
        Assert.That(editable.GetComponentInChildren<BoxCollider>().enabled, Is.True);

        // 只剩被排除的源方块时，重建仍复用外围烘焙结果。
        Invoke("Rebuild");
        ((Behaviour)surface).enabled = false;
        ((Behaviour)surface).enabled = true;
        Assert.That(Triangles(), Is.EqualTo(12));
        Assert.That(intact.forceRenderingOff, Is.False);
        Assert.That((int)surfaceType.GetProperty("CollisionColliderCount").GetValue(surface),
            Is.EqualTo(1));
        Assert.That((bool)surfaceType.GetMethod("SetBlockActive").Invoke(surface,
            new object[] { Vector3.right, false }), Is.False);
    }

    [Test]
    public void InactiveEditableRegionRetainsSourcesAndStaysOutsideBakedData()
    {
        AddCube(Vector3.zero);
        var editable = AddEditableRegion(Vector3.right);
        editable.SetActive(false);
        bakedMeshes.AddRange(BakePlatform());
        Assert.That(BakedBlockCount(), Is.EqualTo(1));
        Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
        baker.GetMethod("StripSourceHierarchy").Invoke(null, new object[] { surface });
        Assert.That(editable.GetComponentsInChildren<MeshFilter>(true).Length, Is.EqualTo(1));
        Assert.That(editable.activeSelf, Is.False);
    }

    [TestCase("MissingMesh")]
    [TestCase("UnreadableMesh")]
    [TestCase("MultipleSubMeshes")]
    [TestCase("MultipleMaterials")]
    [TestCase("MissingMaterial")]
    [TestCase("Lightmapped")]
    public void BakeStrippingPreservesSourcesThatDoNotEnterBakedData(string reason)
    {
        var included = AddCube(Vector3.zero);
        var rejected = AddCubeWithFragments(Vector3.right);
        Transform rejectedContainer = rejected.transform.parent;
        Transform rejectedFragments = rejectedContainer.Find("Fragments");
        MeshFilter filter = rejected.GetComponent<MeshFilter>();
        MeshRenderer renderer = rejected.GetComponent<MeshRenderer>();
        BoxCollider collider = rejected.GetComponent<BoxCollider>();
        if (reason == "MissingMesh") filter.sharedMesh = null;
        if (reason == "UnreadableMesh" || reason == "MultipleSubMeshes")
        {
            Mesh mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            bakedMeshes.Add(mesh);
            filter.sharedMesh = mesh;
            if (reason == "UnreadableMesh") mesh.UploadMeshData(true);
            else mesh.subMeshCount = 2;
        }
        if (reason == "MultipleMaterials") renderer.sharedMaterials = new[] { material, material };
        if (reason == "MissingMaterial") renderer.sharedMaterial = null;
        if (reason == "Lightmapped") renderer.lightmapIndex = 0;
        Mesh sourceMesh = filter.sharedMesh;
        Material[] sourceMaterials = renderer.sharedMaterials;

        bakedMeshes.AddRange(BakePlatform());

        Assert.That(BakedBlockCount(), Is.EqualTo(1), "不合格源不进入烘焙数据。");
        Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
        baker.GetMethod("StripSourceHierarchy").Invoke(null, new object[] { surface });

        Assert.That(included == null, Is.True, "成功烘焙的源由合并几何替代。");
        Assert.That(rejected != null, Is.True, "未进入烘焙数据的源保留在场景层级。");
        Assert.That(rejectedContainer != null, Is.True);
        Assert.That(rejectedFragments != null, Is.True);
        Assert.That(filter.sharedMesh, Is.SameAs(sourceMesh));
        CollectionAssert.AreEqual(sourceMaterials, renderer.sharedMaterials);
        Assert.That(renderer.forceRenderingOff, Is.False);
        Assert.That(renderer.enabled, Is.True);
        Assert.That(collider.enabled, Is.True);
        Assert.That((bool)surfaceType.GetProperty("HasBakeSources").GetValue(surface), Is.False);

        Invoke("Rebuild");

        Assert.That(Triangles(), Is.EqualTo(12), "重建保留成功烘焙的几何。");
        Assert.That(renderer.forceRenderingOff, Is.False);
        Assert.That(collider.enabled, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void StrippingSharedSourceContainerPreservesUnbakedChildren(bool excludeChild)
    {
        var included = AddCubeWithFragments(Vector3.zero);
        Transform container = included.transform.parent;
        container.name = "Cube_SharedSources";
        Transform fragments = container.Find("Fragments");
        var retained = AddCube(Vector3.right);
        retained.transform.SetParent(container, false);
        MeshRenderer retainedRenderer = retained.GetComponent<MeshRenderer>();
        if (excludeChild)
        {
            Type exclusionType = Type.GetType(
                "Core.Scripts.VoxelPlatform.Baking.VoxelPlatformBakeExclusion, Assembly-CSharp");
            retained.AddComponent(exclusionType);
        }
        else retainedRenderer.sharedMaterial = null;
        bakedMeshes.AddRange(BakePlatform());
        Assert.That(BakedBlockCount(), Is.EqualTo(1));

        Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
        baker.GetMethod("StripSourceHierarchy").Invoke(null, new object[] { surface });

        Assert.That(included == null, Is.True, "共用容器中的成功源由烘焙几何替代。");
        Assert.That(container != null, Is.True, "容器继续承载未烘焙的子对象。");
        Assert.That(fragments != null, Is.True);
        Assert.That(retained != null, Is.True);
        Assert.That(retained.transform.parent, Is.SameAs(container));
        Assert.That(retainedRenderer.forceRenderingOff, Is.False);
        Assert.That(retained.GetComponent<BoxCollider>().enabled, Is.True);
        Assert.That(Triangles(), Is.EqualTo(12));
    }

    [Test]
    public void StrippingSharedSourceContainerPreservesOtherRendererTypes()
    {
        var included = AddCubeWithFragments(Vector3.zero);
        Transform container = included.transform.parent;
        container.name = "Cube_SharedSources";
        var overlay = new GameObject("OverlayRenderer");
        overlay.transform.SetParent(container, false);
        LineRenderer lineRenderer = overlay.AddComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
        lineRenderer.SetPosition(0, Vector3.zero);
        lineRenderer.SetPosition(1, Vector3.right);

        bakedMeshes.AddRange(BakePlatform());
        Assert.That(BakedBlockCount(), Is.EqualTo(1));

        Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
        baker.GetMethod("StripSourceHierarchy").Invoke(null, new object[] { surface });

        Assert.That(included == null, Is.True);
        Assert.That(container != null, Is.True, "未登记的非 MeshRenderer 需要保留其容器。");
        Assert.That(overlay != null, Is.True);
        Assert.That(overlay.GetComponent<LineRenderer>(), Is.SameAs(lineRenderer));
        Assert.That(Triangles(), Is.EqualTo(12));
    }

    [Test]
    public void PlatformWithOnlyEditableRegionsHasNoBakeSources()
    {
        AddEditableRegion(Vector3.zero);
        Assert.That((bool)surfaceType.GetProperty("HasBakeSources").GetValue(surface), Is.False);
        var exception = Assert.Throws<TargetInvocationException>(BakePlatformWithoutSource);
        Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
    }

    [Test]
    public void StrippedPlatformRebuildReusesBakedGeometryAndCannotOverwriteBake()
    {
        var cube = AddCube(Vector3.zero);
        bakedMeshes.AddRange(BakePlatform());
        UnityEngine.Object.DestroyImmediate(cube);
        Invoke("Rebuild");
        Assert.That(Triangles(), Is.EqualTo(12));
        Assert.That((int)surfaceType.GetProperty("CollisionColliderCount").GetValue(surface), Is.EqualTo(1));

        var exception = Assert.Throws<TargetInvocationException>(BakePlatformWithoutSource);
        Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
        Assert.That(Triangles(), Is.EqualTo(12));
        Assert.That((bool)surfaceType.GetProperty("HasBakedSurface").GetValue(surface), Is.True);
    }

    [Test]
    public void NestedPrefabBakeReferencesPureFragmentPrefabWithoutIntact()
    {
        const string cubePath =
            "Assets/Core/Prefabs/MinecraftClassic/Cube_stone.prefab";
        const string fragmentPath =
            "Assets/Core/Prefabs/MinecraftClassic/Fragments_stone.prefab";
        const string wrapperPath = "Assets/Tests/Editor/PlatformOptimization/FragmentReferenceTest.prefab";
        GameObject instance = null;
        try
        {
            var cubePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cubePath);
            var fragmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fragmentPath);
            Assert.That(fragmentPrefab, Is.Not.Null, "Cube 需要配套的纯碎块 Prefab。");
            Assert.That(fragmentPrefab.transform.Find("Intact"), Is.Null);
            var nestedCube = (GameObject)PrefabUtility.InstantiatePrefab(cubePrefab);
            nestedCube.transform.SetParent(root.transform, false);
            var wrapper = PrefabUtility.SaveAsPrefabAsset(root, wrapperPath);
            instance = (GameObject)PrefabUtility.InstantiatePrefab(wrapper);
            var instanceSurface = instance.GetComponent(surfaceType);
            bakedMeshes.AddRange(BakePlatform(instanceSurface));
            var saved = (System.Collections.IEnumerable)surfaceType.GetField("bakedFragments",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instanceSurface);
            foreach (var fragment in saved)
            {
                var storedPrefab = (GameObject)fragment.GetType().GetField("FragmentPrefab").GetValue(fragment);
                Assert.That(AssetDatabase.GetAssetPath(storedPrefab), Is.EqualTo(fragmentPath));
                Assert.That(storedPrefab, Is.SameAs(fragmentPrefab));
            }
        }
        finally
        {
            if (instance) UnityEngine.Object.DestroyImmediate(instance);
            AssetDatabase.DeleteAsset(wrapperPath);
        }
    }

    [Test]
    public void PureFragmentPrefabsOmitIntactAndKeepBurst()
    {
        Type burstType = Type.GetType(
            "Core.Scripts.VoxelPlatform.Fragments.FragmentBurst, Assembly-CSharp");
        Assert.That(burstType, Is.Not.Null, "碎块表现脚本需要存在于运行程序集。");
        string[] names =
        {
            "Fragments_stone",
            "Fragments_stonebrick",
            "Fragments_stonebrick_cracked",
            "Fragments_stonebrick_mossy"
        };
        foreach (string name in names)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Core/Prefabs/MinecraftClassic/" + name + ".prefab");
            Assert.That(prefab, Is.Not.Null, name);
            Assert.That(prefab.transform.Find("Intact"), Is.Null, name + " 不应包含完整方块。");
            Assert.That(prefab.GetComponentsInChildren(burstType, true).Length, Is.EqualTo(1), name);
            Assert.That(prefab.GetComponentsInChildren<MeshCollider>(true).Length, Is.EqualTo(16), name);
        }
    }

    [Test]
    public void SetBlockActiveCreatesFragmentsOnlyWhenTheBlockIsDestroyed()
    {
        AddCubeWithFragments(Vector3.zero);
        bakedMeshes.AddRange(BakePlatform());
        Invoke("UseBakedSurface");

        Assert.That(root.transform.Find("FragmentsRuntime"), Is.Null);
        var setBlockActive = surfaceType.GetMethod("SetBlockActive", BindingFlags.Public | BindingFlags.Instance);
        Assert.That(setBlockActive, Is.Not.Null);
        Assert.That((bool)setBlockActive.Invoke(surface, new object[] { Vector3.zero, false }), Is.True);

        var runtimeFragments = root.transform.Find("FragmentsRuntime");
        Assert.That(runtimeFragments, Is.Not.Null);
        Assert.That(runtimeFragments.GetComponentsInChildren<Transform>(true)
            .Any(IsFragmentsNode), Is.True);
    }

    [Test]
    public void FragmentPoolReusesInstanceAfterRestoreAndDestroy()
    {
        AddCubeWithFragments(Vector3.zero);
        bakedMeshes.AddRange(BakePlatform());
        Invoke("UseBakedSurface");
        var setBlockActive = surfaceType.GetMethod("SetBlockActive", BindingFlags.Public | BindingFlags.Instance);

        Assert.That((bool)setBlockActive.Invoke(surface, new object[] { Vector3.zero, false }), Is.True);
        Transform runtime = root.transform.Find("FragmentsRuntime");
        Assert.That(runtime, Is.Not.Null);
        Assert.That(runtime.childCount, Is.EqualTo(1));
        GameObject instance = runtime.GetChild(0).gameObject;

        // 恢复方块：实例停用后留在池里，不再立刻销毁。
        Assert.That((bool)setBlockActive.Invoke(surface, new object[] { Vector3.zero, true }), Is.True);
        Assert.That(runtime.childCount, Is.EqualTo(1));
        Assert.That(runtime.GetChild(0).gameObject, Is.SameAs(instance));
        Assert.That(instance.activeSelf, Is.False);

        // 再次破坏：从池里取回同一个实例，层级里不会多出副本。
        Assert.That((bool)setBlockActive.Invoke(surface, new object[] { Vector3.zero, false }), Is.True);
        Assert.That(runtime.childCount, Is.EqualTo(1));
        Assert.That(runtime.GetChild(0).gameObject, Is.SameAs(instance));
        Assert.That(instance.activeSelf, Is.True);
    }

    [Test]
    public void PlatformClearFlushesFragmentPool()
    {
        AddCubeWithFragments(Vector3.zero);
        bakedMeshes.AddRange(BakePlatform());
        Invoke("UseBakedSurface");
        var setBlockActive = surfaceType.GetMethod("SetBlockActive", BindingFlags.Public | BindingFlags.Instance);
        Assert.That((bool)setBlockActive.Invoke(surface, new object[] { Vector3.zero, false }), Is.True);
        Assert.That(root.transform.Find("FragmentsRuntime").childCount, Is.EqualTo(1));

        object runtime = GetRuntime();
        MethodInfo clear = runtime.GetType().GetMethod("Clear", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(clear, Is.Not.Null, "运行状态需要统一的清理入口。");
        clear.Invoke(runtime, null);

        // 清空时池内实例一并销毁，平台停用后不残留碎块对象。
        Assert.That(root.transform.Find("FragmentsRuntime").childCount, Is.Zero);
    }

    [Test]
    public void FragmentsAlignWithOffsetIntactUnderTransformedPlatform()
    {
        root.transform.SetPositionAndRotation(new Vector3(10, 5, -8), Quaternion.Euler(0, 35, 0));
        root.transform.localScale = new Vector3(2, 1.5f, 2);
        var intact = AddCubeWithFragments(new Vector3(3, 1, 2));
        intact.transform.localPosition = Vector3.up * 0.5f;
        var fragments = intact.transform.parent.Find("Fragments");
        fragments.localPosition = intact.transform.localPosition;
        Vector3 expected = fragments.GetChild(0).position;
        Invoke("Rebuild");
        Assert.That((bool)surfaceType.GetMethod("SetBlockActive").Invoke(surface,
            new object[] { new Vector3(3, 1.5f, 2), false }), Is.True);

        var runtimeNode = root.transform.Find("FragmentsRuntime").GetComponentsInChildren<Transform>(true)
            .Single(IsFragmentsNode);
        Assert.That(Vector3.Distance(runtimeNode.position, expected), Is.LessThan(0.0001f));
    }

    [TestCase(-1.5f)]
    [TestCase(7.5f)]
    public void RayDestructionIdentifiesAndDestroysOneBlock(float x)
    {
        root.transform.SetPositionAndRotation(new Vector3(40, 20, -30), Quaternion.Euler(0, 35, 0));
        root.transform.localScale = new Vector3(2, 1.5f, 2);
        Vector3 center = new Vector3(x, 6.4f, -4.5f);
        var cube = AddCubeWithFragments(center);
        bakedMeshes.AddRange(BakePlatform());
        cube.transform.parent.gameObject.SetActive(false);
        Invoke("UseBakedSurface");
        Physics.SyncTransforms();
        var ray = new Ray(root.transform.TransformPoint(center + Vector3.up * 3), -root.transform.up);
        object result = DestroyFromRay(ray, 10, ~0, 0.45f);

        Assert.That(Result<Vector3?>(result, "HitPoint").HasValue, Is.True);
        Assert.That(Vector3.Distance(Result<Vector3?>(result, "HitPoint").Value,
            root.transform.TransformPoint(center + Vector3.up * 0.5f)), Is.LessThan(0.0001f));
        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(0.45f));
        Assert.That(Triangles(), Is.EqualTo(0));
        Assert.That(root.transform.Find("FragmentsRuntime").gameObject.activeSelf, Is.True);
        Physics.SyncTransforms();
        Assert.That(root.transform.Find("CombinedCollision")
            .GetComponentsInChildren<MeshCollider>().Length, Is.EqualTo(0));
        object miss = DestroyFromRay(ray, 10, ~0, 0.45f);
        Assert.That(Result<Vector3?>(miss, "HitPoint").HasValue, Is.False);
        Assert.That(Result<int>(miss, "DestroyedBlockCount"), Is.Zero);
        Assert.That(Result<float>(miss, "Radius"), Is.EqualTo(0.45f));
    }

    [Test]
    public void CollisionHitLooksUpOnlyBlocksFromItsChunk()
    {
        // 两块方块落在不同空间区块，命中原点区块时只应返回该区块的候选列表。
        AddCube(Vector3.zero);
        AddCube(new Vector3(16, 0, 0));
        Invoke("Rebuild");

        var runtimeField = surfaceType.GetField("runtime", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        object runtime = runtimeField.GetValue(surface);
        object meshes = runtime.GetType().GetProperty("Meshes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(runtime);
        object collisions = meshes.GetType().GetProperty("Collisions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(meshes);
        MethodInfo tryGetChunk = collisions.GetType().GetMethod("TryGetChunk", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(tryGetChunk, Is.Not.Null);
        object blocks = runtime.GetType().GetField("blocks", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(runtime);
        Assert.That(blocks, Is.Not.Null);
        MethodInfo tryGetChunkBlocks = blocks.GetType().GetMethod("TryGetChunkBlocks",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(tryGetChunkBlocks, Is.Not.Null);

        Physics.SyncTransforms();
        var collider = root.transform.Find("CombinedCollision")
            .GetComponentsInChildren<MeshCollider>()
            .Single(HitsFromAbove);
        object[] arguments = { collider, Vector3Int.zero };
        Assert.That((bool)tryGetChunk.Invoke(collisions, arguments), Is.True);
        Assert.That((Vector3Int)arguments[1], Is.EqualTo(Vector3Int.zero));

        object[] blockArguments = { (Vector3Int)arguments[1], null };
        Assert.That((bool)tryGetChunkBlocks.Invoke(blocks, blockArguments), Is.True);
        var blockList = (System.Collections.ICollection)blockArguments[1];
        Assert.That(blockList.Count, Is.EqualTo(1));
    }

    [Test]
    public void RuntimeStoresBlocksOnlyInsideItsChunkIndex()
    {
        AddCube(new Vector3(-1.5f, 0, 0));
        AddCube(new Vector3(16, 0, 0));
        Invoke("Rebuild");

        object runtime = GetRuntime();
        Type runtimeType = runtime.GetType();
        Assert.That(runtimeType.GetField("Blocks", BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance), Is.Null);
        var blocksField = runtimeType.GetField("blocks", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(blocksField, Is.Not.Null);
        object blocks = blocksField.GetValue(runtime);
        Assert.That(blocks.GetType().GetField("Blocks", BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance), Is.Null);
        var chunksField = blocks.GetType().GetField("chunks", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(chunksField, Is.Not.Null);
        var chunks = (System.Collections.IDictionary)chunksField.GetValue(blocks);
        Assert.That(chunks.Count, Is.EqualTo(2));
        Assert.That(chunks.Contains(new Vector3Int(-1, 0, 0)), Is.True);
    }

    [Test]
    public void HorizontalDestructionDestroysBlockCentersAcrossAllHeightChunks()
    {
        root.transform.SetPositionAndRotation(new Vector3(20, 5, -10), Quaternion.Euler(0, 35, 0));
        root.transform.localScale = new Vector3(2, 1.5f, 2);
        var center = AddCubeWithFragments(new Vector3(-7.75f, 0, -7.75f));
        var adjacentHeight = AddCubeWithFragments(new Vector3(-8.25f, 40, -7.75f));
        var adjacentHeightSameColumn = AddCubeWithFragments(new Vector3(-7.75f, 81, -7.75f));
        var outsideRadius = AddCubeWithFragments(new Vector3(-6.75f, 0, -7.75f));
        var far = AddCubeWithFragments(new Vector3(16, 0, 0));
        Invoke("Rebuild");

        Vector3 worldCenter = root.transform.TransformPoint(new Vector3(-7.75f, 0, -7.75f));
        object result = DestroyAt(worldCenter, 1.1f);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(3));
        Assert.That(center.activeSelf, Is.False);
        Assert.That(adjacentHeight.activeSelf, Is.False);
        Assert.That(adjacentHeightSameColumn.activeSelf, Is.False);
        Assert.That(outsideRadius.activeSelf, Is.True);
        Assert.That(far.activeSelf, Is.True);
    }

    [Test]
    public void HorizontalDestructionCrossesNegativeWorldChunkCornerWithoutDuplicates()
    {
        var blocks = new[]
        {
            AddCubeWithFragments(new Vector3(-8.25f, 0, -8.25f)),
            AddCubeWithFragments(new Vector3(-7.75f, 0, -8.25f)),
            AddCubeWithFragments(new Vector3(-8.25f, 0, -7.75f)),
            AddCubeWithFragments(new Vector3(-7.75f, 0, -7.75f))
        };
        var outsideCorner = AddCubeWithFragments(new Vector3(-7.5f, 0, -7.5f));
        Invoke("Rebuild");

        object result = DestroyAt(new Vector3(-8, 0, -8), 0.36f);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(4));
        Assert.That(blocks.All(IsInactive), Is.True);
        Assert.That(outsideCorner.activeSelf, Is.True);
    }

    [Test]
    public void HorizontalDestructionDoesNotVisitDistantWorldChunkColumns()
    {
        var nearby = AddCubeWithFragments(Vector3.zero);
        var farX = AddCubeWithFragments(new Vector3(80, 0, 0));
        var farZ = AddCubeWithFragments(new Vector3(0, 0, -80));
        Invoke("Rebuild");

        object result = DestroyAt(Vector3.zero, 0.5f);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(nearby.activeSelf, Is.False);
        Assert.That(farX.activeSelf, Is.True);
        Assert.That(farZ.activeSelf, Is.True);
        object runtime = GetRuntime();
        object destructionTargeting = runtime.GetType()
            .GetField("destructionTargeting", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runtime);
        Assert.That(destructionTargeting, Is.Not.Null);
        PropertyInfo candidateCount = destructionTargeting.GetType().GetProperty(
            "LastCandidateColumnCount",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(candidateCount, Is.Not.Null,
            "运行时应记录本次圆形查询实际检查的水平 chunk 列数。");
        Assert.That((int)candidateCount.GetValue(destructionTargeting), Is.EqualTo(1));
    }

    [Test]
    public void RuntimeDestroyAroundWorldCenterUsesOnlyNearbyColumns()
    {
        var nearby = AddCube(Vector3.zero);
        var farX = AddCube(new Vector3(80, 0, 0));
        var farZ = AddCube(new Vector3(0, 0, -80));
        Invoke("Rebuild");

        object runtime = GetRuntime();
        MethodInfo destroyAround = runtime.GetType().GetMethod("DestroyBlocksAroundWorldCenter",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(destroyAround, Is.Not.Null, "运行状态需要按世界中心结算破坏。");
        int destroyed = (int)destroyAround.Invoke(runtime, new object[] { Vector3.zero, 0.5f, null });

        Assert.That(destroyed, Is.EqualTo(1));
        Assert.That(nearby.activeSelf, Is.False);
        Assert.That(farX.activeSelf, Is.True);
        Assert.That(farZ.activeSelf, Is.True);
        object destructionTargeting = runtime.GetType()
            .GetField("destructionTargeting", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(runtime);
        PropertyInfo candidateCount = destructionTargeting.GetType().GetProperty(
            "LastCandidateColumnCount",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(candidateCount, Is.Not.Null,
            "运行时应记录本次圆形查询实际检查的水平 chunk 列数。");
        Assert.That((int)candidateCount.GetValue(destructionTargeting), Is.EqualTo(1));
    }

    [Test]
    public void AttackPathHelpersAreNotPublicPlatformApi()
    {
        Assert.That(surfaceType.GetMethod("DestroyBlocks", BindingFlags.Public | BindingFlags.Instance),
            Is.Null);
        Assert.That(surfaceType.GetMethod("DestroyBlocksIn", BindingFlags.Public | BindingFlags.Instance),
            Is.Null);
        Assert.That(surfaceType.GetMethod("TryGetBlockPosition", BindingFlags.Public | BindingFlags.Instance),
            Is.Null);
        Assert.That(surfaceType.GetMethod("DestroyBlockAtHit", BindingFlags.Public | BindingFlags.Instance),
            Is.Null);
        Assert.That(destructionType.GetMethod("Destroy", BindingFlags.Public | BindingFlags.Static),
            Is.Null);
        Assert.That(destructionType.GetMethod("DestroyAt", BindingFlags.Public | BindingFlags.Instance),
            Is.Not.Null);
        Assert.That(destructionType.GetMethod("DestroyFromRay", BindingFlags.Public | BindingFlags.Instance),
            Is.Not.Null);
    }

    [Test]
    public void RuntimeCollaboratorsArePublic()
    {
        string[] typeNames =
        {
            "Core.Scripts.VoxelPlatform.VoxelPlatformRuntime",
            "Core.Scripts.VoxelPlatform.VoxelPlatformResources",
            "Core.Scripts.VoxelPlatform.Data.VoxelPlatformBlockTable",
            "Core.Scripts.VoxelPlatform.Rendering.VoxelPlatformChunkUpdates",
            "Core.Scripts.VoxelPlatform.Rendering.VoxelPlatformCombineBuffer",
            "Core.Scripts.VoxelPlatform.Destruction.VoxelPlatformDestructionTargeting",
            "Core.Scripts.VoxelPlatform.Baking.VoxelPlatformSourceSync"
        };
        foreach (string typeName in typeNames)
        {
            Type type = Type.GetType(typeName + ", Assembly-CSharp");
            Assert.That(type, Is.Not.Null, typeName + " 应存在于运行程序集。");
            Assert.That(type.IsPublic, Is.True, typeName + " 应为公开类型。");
        }
    }

    [Test]
    public void RuntimeRebuildsDestroysAndClearsWithoutPlatformComponent()
    {
        UnityEngine.Object.DestroyImmediate(surface);
        var first = AddCubeWithFragments(new Vector3(7, 0, 0));
        var second = AddCubeWithFragments(new Vector3(8, 0, 0));
        Type resourcesType = Type.GetType("Core.Scripts.VoxelPlatform.VoxelPlatformResources, Assembly-CSharp");
        Type runtimeType = Type.GetType("Core.Scripts.VoxelPlatform.VoxelPlatformRuntime, Assembly-CSharp");
        Assert.That(resourcesType, Is.Not.Null);
        Assert.That(runtimeType, Is.Not.Null);
        object resources = Activator.CreateInstance(resourcesType,
            new object[] { root.transform, null, null, null });
        object blocks = Activator.CreateInstance(surfaceType.GetField("bakedBlocks",
            BindingFlags.NonPublic | BindingFlags.Instance).FieldType);
        object chunks = Activator.CreateInstance(surfaceType.GetField("bakedChunks",
            BindingFlags.NonPublic | BindingFlags.Instance).FieldType);
        object fragments = Activator.CreateInstance(surfaceType.GetField("bakedFragments",
            BindingFlags.NonPublic | BindingFlags.Instance).FieldType);
        object renderSettings = Activator.CreateInstance(surfaceType.GetField("bakedRenderSettings",
            BindingFlags.NonPublic | BindingFlags.Instance).FieldType);
        object runtime = Activator.CreateInstance(runtimeType,
            new[] { resources, blocks, chunks, fragments, renderSettings });
        object meshes = runtimeType.GetProperty("Meshes").GetValue(runtime);
        PropertyInfo triangleCount = meshes.GetType().GetProperty("RenderedTriangleCount");
        MethodInfo clear = runtimeType.GetMethod("Clear");
        try
        {
            runtimeType.GetMethod("Rebuild").Invoke(runtime, null);
            Assert.That(root.GetComponent(surfaceType), Is.Null);
            Assert.That((int)triangleCount.GetValue(meshes), Is.EqualTo(20));
            Assert.That(first.GetComponent<MeshRenderer>().forceRenderingOff, Is.True);

            MethodInfo setBlockActive = runtimeType.GetMethod("SetBlockActive");
            Assert.That(setBlockActive.Invoke(runtime, new object[] { new Vector3(8, 0, 0), false }), Is.True);
            Assert.That(second.activeSelf, Is.False);
            Assert.That((int)triangleCount.GetValue(meshes), Is.EqualTo(12));
            Assert.That(root.transform.Find("FragmentsRuntime").childCount, Is.GreaterThan(0));
            Assert.That(setBlockActive.Invoke(runtime, new object[] { new Vector3(8, 0, 0), true }), Is.True);
            Assert.That(second.activeSelf, Is.True);
            Assert.That((int)triangleCount.GetValue(meshes), Is.EqualTo(20));

            clear.Invoke(runtime, null);
            runtimeClearMethod = clear;
            runtimeClearTarget = runtime;
            Assert.DoesNotThrow(ClearRuntimeState);
            Assert.That(first.GetComponent<MeshRenderer>().forceRenderingOff, Is.False);
            Assert.That((int)triangleCount.GetValue(meshes), Is.Zero);
            Assert.That(root.transform.Find("CombinedSurface").gameObject.activeSelf, Is.False);

            runtimeType.GetMethod("Rebuild").Invoke(runtime, null);
            Assert.That((int)triangleCount.GetValue(meshes), Is.EqualTo(20));
        }
        finally
        {
            clear.Invoke(runtime, null);
        }
    }

    [Test]
    public void RuntimeClearRestoresSourceRenderingAndIsRepeatable()
    {
        var intact = AddCube(Vector3.zero);
        var sourceRenderer = intact.GetComponent<MeshRenderer>();
        Invoke("Rebuild");
        Assert.That(sourceRenderer.forceRenderingOff, Is.True);
        Assert.That(Triangles(), Is.EqualTo(12));

        object runtime = GetRuntime();
        MethodInfo clear = runtime.GetType().GetMethod("Clear", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(clear, Is.Not.Null, "运行状态需要统一的清理入口。");
        clear.Invoke(runtime, null);

        Assert.That(sourceRenderer.forceRenderingOff, Is.False);
        Assert.That(Triangles(), Is.Zero);
        Assert.That(root.transform.Find("CombinedSurface").gameObject.activeSelf, Is.False);

        // 重复清理不抛异常，也不残留运行资源。
        runtimeClearMethod = clear;
        runtimeClearTarget = runtime;
        Assert.DoesNotThrow(ClearRuntimeState);
        Assert.That(sourceRenderer.forceRenderingOff, Is.False);
        Assert.That(Triangles(), Is.Zero);

        Invoke("Rebuild");
        Assert.That(sourceRenderer.forceRenderingOff, Is.True);
        Assert.That(Triangles(), Is.EqualTo(12));
    }

    [Test]
    public void FragmentRootSurvivesRuntimeRecreationWithoutDuplication()
    {
        AddCubeWithFragments(Vector3.zero);
        Invoke("Rebuild");
        Assert.That((bool)surfaceType.GetMethod("SetBlockActive").Invoke(surface,
            new object[] { Vector3.zero, false }), Is.True);
        Transform fragmentRoot = root.transform.Find("FragmentsRuntime");
        Assert.That(fragmentRoot, Is.Not.Null);

        surfaceType.GetMethod("OnBeforeSerialize").Invoke(surface, null);
        FieldInfo fragmentRootField = surfaceType.GetField("fragmentRoot",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(fragmentRootField.GetValue(surface), Is.EqualTo(fragmentRoot));

        // 重新执行 Awake 会重建运行状态，节点引用必须沿用同一批对象。
        surfaceType.GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(surface, null);
        Invoke("Rebuild");

        Assert.That(root.transform.Find("FragmentsRuntime"), Is.SameAs(fragmentRoot));
        Assert.That(root.transform.Cast<Transform>().Count(IsFragmentsRuntime), Is.EqualTo(1));
        Assert.That((bool)surfaceType.GetMethod("SetBlockActive").Invoke(surface,
            new object[] { Vector3.zero, false }), Is.True);
        Assert.That(root.transform.Find("FragmentsRuntime"), Is.SameAs(fragmentRoot));
    }

    [Test]
    public void DestructionTriggerRegionApiStillDestroysBlocks()
    {
        var intact = AddCubeWithFragments(Vector3.zero);
        Invoke("Rebuild");
        var regionObject = new GameObject("DestructionRegion");
        var region = regionObject.AddComponent<SphereCollider>();
        region.radius = 0.6f;

        MethodInfo destroyInRegions = destructionType.GetMethod("DestroyInRegions",
            BindingFlags.Public | BindingFlags.Instance);
        Assert.That(destroyInRegions, Is.Not.Null);
        EnsureDestructionService();
        int destroyed = (int)destroyInRegions.Invoke(destruction,
            new object[] { new Collider[] { region }, 0.25f });

        Assert.That(destroyed, Is.EqualTo(1));
        Assert.That(intact.activeSelf, Is.False);
        UnityEngine.Object.DestroyImmediate(regionObject);
    }

    [Test]
    public void VectorDestructionReturnsInputCenter()
    {
        AddCubeWithFragments(new Vector3(7.75f, 0, 0));
        AddCubeWithFragments(new Vector3(8, 24, 0));
        Invoke("Rebuild");

        Vector3 center = new Vector3(7.75f, 3.25f, 0);
        object result = DestroyAt(center, 0.45f);

        Assert.That(Result<Vector3?>(result, "HitPoint").HasValue, Is.True);
        Assert.That(Result<Vector3?>(result, "HitPoint").Value, Is.EqualTo(center));
        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(2));
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(0.45f));
    }

    [Test]
    public void RayDestructionMissReturnsEmptyResultWithoutDestroyingBlocks()
    {
        var intact = AddCubeWithFragments(Vector3.zero);
        Invoke("Rebuild");

        object result = DestroyFromRay(
            new Ray(new Vector3(0, 3, 0), Vector3.up), 10, ~0, 0.45f);

        Assert.That(Result<Vector3?>(result, "HitPoint").HasValue, Is.False);
        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.Zero);
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(0.45f));
        Assert.That(intact.activeSelf, Is.True);
    }

    [Test]
    public void RayDestructionSkipsSelfFragmentsAndNonPlatformHits()
    {
        var intact = AddCubeWithFragments(Vector3.zero);
        Invoke("Rebuild");

        var player = new GameObject("Player");
        player.transform.position = new Vector3(0, 4, 0);
        player.AddComponent<BoxCollider>();
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.name = "NonPlatformBlocker";
        blocker.transform.position = new Vector3(0, 2, 0);
        var fragment = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fragment.name = "FragmentBlocker";
        fragment.layer = LayerMask.NameToLayer("Fragment");
        Assert.That(fragment.layer, Is.GreaterThanOrEqualTo(0), "项目需要配置 Fragment 层。");
        fragment.transform.position = new Vector3(0, 1.5f, 0);
        Physics.SyncTransforms();

        object result = DestroyFromRay(
            new Ray(new Vector3(0, 6, 0), Vector3.down), 10, ~0, player.transform, 0.45f);

        Assert.That(Result<Vector3?>(result, "HitPoint").HasValue, Is.True);
        Assert.That(Result<Vector3?>(result, "HitPoint").Value.y, Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(intact.activeSelf, Is.False);

        UnityEngine.Object.DestroyImmediate(player);
        UnityEngine.Object.DestroyImmediate(blocker);
        UnityEngine.Object.DestroyImmediate(fragment);
    }

    [Test]
    public void AttackReturnsTheRayDestructionResultToItsCaller()
    {
        var statsObject = new GameObject("AttackTestStats");
        statsObject.SetActive(false);
        serviceObjects.Add(statsObject);
        Component stats = statsObject.AddComponent(Type.GetType("Core.Scripts.Character.Stats.StatsManager, Assembly-CSharp"));
        ScriptableObject statsConfig = ScriptableObject.CreateInstance(Type.GetType("Core.Scripts.SO.PlayerStatsSO, Assembly-CSharp"));
        serviceObjects.Add(statsConfig);
        SetField(stats, "statsConfig", statsConfig);
        SetField(stats, "healthChangedEvent", CreateEvent("VoidEventSO"));
        SetField(stats, "statsChangedEvent", CreateEvent("VoidEventSO"));
        stats.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(stats, null);
        stats.GetType().GetMethod("MultiplyAttackRange").Invoke(stats, new object[] { 3f });
        AddCubeWithFragments(Vector3.zero);
        AddCubeWithFragments(Vector3.right);
        Invoke("Rebuild");
        Physics.SyncTransforms();

        var attackObject = new GameObject("Attack");
        attackObject.SetActive(false);
        serviceObjects.Add(attackObject);
        Component attack = attackObject.AddComponent(
            Type.GetType("Core.Scripts.Gameplay.Interactions.Attack, Assembly-CSharp"));
        attackObject.transform.position = new Vector3(0, 3, 0);
        attackObject.transform.forward = Vector3.down;
        SetField(attack, "playerRoot", attackObject.transform);
        SetField(attack, "aimSource", attackObject.transform);
        SetField(attack, "gameStartEventSO", CreateEvent("VoidEventSO"));
        SetField(attack, "retryEventSO", CreateEvent("VoidEventSO"));
        ScriptableObject presentation = CreateEvent("DestructionEventSO");
        SetField(attack, "destructionEventSO", presentation);
        var counter = new DestructionCounter();
        EventInfo presentationEvent = presentation.GetType().GetEvent("DestructionEvent");
        Type payload = presentationEvent.EventHandlerType.GetGenericArguments()[0];
        presentationEvent.AddEventHandler(presentation, Delegate.CreateDelegate(
            presentationEvent.EventHandlerType, counter,
            typeof(DestructionCounter).GetMethod("Record").MakeGenericMethod(payload)));
        EnsureDestructionService();
        MethodInfo attackFromCrosshair = attack.GetType().GetMethod("AttackFromCrosshair",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(attackFromCrosshair, Is.Not.Null, "Attack 应返回其委托给破坏接口的结果。");
        object result = attackFromCrosshair.Invoke(attack, null);

        Assert.That(Result<Vector3?>(result, "HitPoint").HasValue, Is.True);
        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(2));
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(1.35f).Within(0.0001f));
        Assert.That(counter.Count, Is.Zero, "直接调用只进行同步本地结算，不发布攻击表现。");

        UnityEngine.Object.DestroyImmediate(attackObject);
    }

    [Test]
    public void DestructionInspectorParametersSurviveEditorSerialization()
    {
        var sourceObject = new GameObject("SerializedDestructionSource");
        sourceObject.SetActive(false);
        serviceObjects.Add(sourceObject);
        Component source = sourceObject.AddComponent(destructionType);
        var serialized = new SerializedObject(source);
        serialized.FindProperty("reachDistance").floatValue = 8f;
        serialized.FindProperty("hitLayers").intValue = 1 << 7;
        serialized.FindProperty("destructionRadius").floatValue = 1.25f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var restoredObject = new GameObject("SerializedDestructionRestored");
        restoredObject.SetActive(false);
        serviceObjects.Add(restoredObject);
        Component restored = restoredObject.AddComponent(destructionType);

        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), restored);

        var restoredFields = new SerializedObject(restored);
        Assert.That(restoredFields.FindProperty("reachDistance").floatValue, Is.EqualTo(8f));
        Assert.That(restoredFields.FindProperty("hitLayers").intValue, Is.EqualTo(1 << 7));
        Assert.That(restoredFields.FindProperty("destructionRadius").floatValue, Is.EqualTo(1.25f));
    }

    [Test]
    public void ConfiguredAimReadsDistanceLayersAndRadiusAtEachCall()
    {
        var intact = AddCubeWithFragments(Vector3.zero);
        Invoke("Rebuild");
        EnsureDestructionService();
        var aim = new GameObject("ConfiguredAim");
        var player = new GameObject("ConfiguredAimPlayer");
        serviceObjects.Add(aim);
        serviceObjects.Add(player);
        aim.transform.position = new Vector3(0, 5, 0);
        aim.transform.forward = Vector3.down;
        player.transform.position = new Vector3(0, 3, 0);
        SetField(destruction, "reachDistance", 0.1f);
        SetField(destruction, "hitLayers", (LayerMask)~0);
        SetField(destruction, "destructionRadius", 0.1f);
        Physics.SyncTransforms();
        MethodInfo destroyFromAim = destructionType.GetMethod("DestroyFromAim");

        object outsideReach = destroyFromAim.Invoke(destruction,
            new object[] { aim.transform, player.transform });
        Assert.That(Result<Vector3?>(outsideReach, "HitPoint"), Is.Null);
        Assert.That(intact.activeSelf, Is.True);

        SetField(destruction, "reachDistance", 4f);
        SetField(destruction, "hitLayers", (LayerMask)0);
        object excludedLayer = destroyFromAim.Invoke(destruction,
            new object[] { aim.transform, player.transform });
        Assert.That(Result<Vector3?>(excludedLayer, "HitPoint"), Is.Null);
        Assert.That(intact.activeSelf, Is.True);

        SetField(destruction, "hitLayers", (LayerMask)~0);
        SetField(destruction, "destructionRadius", 0.2f);
        object result = destroyFromAim.Invoke(destruction,
            new object[] { aim.transform, player.transform });
        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(0.2f));
        Assert.That(intact.activeSelf, Is.False, "距离补偿和当前配置在本次调用中同步生效。");
    }

    [Test]
    public void ExplicitNetworkRadiusOverridesConfiguredLocalAimRadius()
    {
        var first = AddCubeWithFragments(Vector3.zero);
        var neighbor = AddCubeWithFragments(Vector3.right);
        Invoke("Rebuild");
        EnsureDestructionService();
        SetField(destruction, "destructionRadius", 10f);

        object result = DestroyAt(Vector3.zero, 0.1f);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(0.1f));
        Assert.That(first.activeSelf, Is.False);
        Assert.That(neighbor.activeSelf, Is.True, "显式半径与网络复算语义保持一致。");
    }

    [Test]
    public void ExplicitRayArgumentsOverrideConfiguredAimParameters()
    {
        var first = AddCubeWithFragments(Vector3.zero);
        var neighbor = AddCubeWithFragments(Vector3.right);
        Invoke("Rebuild");
        EnsureDestructionService();
        SetField(destruction, "reachDistance", 0.1f);
        SetField(destruction, "hitLayers", (LayerMask)0);
        SetField(destruction, "destructionRadius", 10f);
        Physics.SyncTransforms();

        object result = DestroyFromRay(new Ray(Vector3.up * 3f, Vector3.down), 10f, ~0, 0.1f);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(Result<float>(result, "Radius"), Is.EqualTo(0.1f));
        Assert.That(first.activeSelf, Is.False);
        Assert.That(neighbor.activeSelf, Is.True);
    }

    [Test]
    public void RayDestructionSkipsDenseNonPlatformHits()
    {
        var intact = AddCubeWithFragments(Vector3.zero);
        Invoke("Rebuild");
        EnsureDestructionService();
        for (int index = 0; index < 5; index++)
        {
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "DenseRayNonPlatform";
            blocker.transform.position = Vector3.up * (1f + index);
            blocker.transform.localScale = Vector3.one * 0.1f;
            serviceObjects.Add(blocker);
        }
        Physics.SyncTransforms();
        Ray ray = new Ray(Vector3.up * 8f, Vector3.down);
        Assert.That(Physics.RaycastAll(ray, 10f, ~0, QueryTriggerInteraction.Ignore).Length,
            Is.GreaterThan(2), "射线需要实际穿过多个非平台碰撞体。");

        object result = DestroyFromRay(ray, 10f, ~0, 0.1f);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(Result<int>(result, "PlatformId"), Is.EqualTo(PlatformId));
        Assert.That(intact.activeSelf, Is.False);
    }

    [Test]
    public void RegisteringSamePlatformReplacesItsIdWithoutKeepingOldMapping()
    {
        var intact = AddCube(Vector3.zero);
        Invoke("Rebuild");
        EnsureDestructionService();
        RegisterPlatform(surface, PlatformId, root.scene);
        RegisterPlatform(surface, PlatformId + 1, root.scene);

        object previous = DestroyRegisteredAt(Vector3.zero, 0.1f, PlatformId);

        Assert.That(Result<Vector3?>(previous, "HitPoint"), Is.Null);
        Assert.That(intact.activeSelf, Is.True, "重复注册覆盖映射后旧 ID 无法结算。");
        object current = DestroyRegisteredAt(Vector3.zero, 0.1f, PlatformId + 1);
        Assert.That(Result<int>(current, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(Result<int>(current, "PlatformId"), Is.EqualTo(PlatformId + 1));
        Assert.That(intact.activeSelf, Is.False);
    }

    [Test]
    public void DuplicatePlatformIdPreservesOriginalRegistration()
    {
        var intact = AddCube(Vector3.zero);
        Invoke("Rebuild");
        EnsureDestructionService();
        var otherRoot = new GameObject("DuplicateIdPlatform");
        serviceObjects.Add(otherRoot);
        Component otherSurface = otherRoot.AddComponent(surfaceType);
        var otherIntact = AddCube(Vector3.right * 5f);
        otherIntact.transform.SetParent(otherRoot.transform, false);
        surfaceType.GetMethod("Rebuild").Invoke(otherSurface, null);
        LogAssert.Expect(LogType.Error, "平台列表存在重复 Platform Id，拒绝注册：" + PlatformId);

        RegisterPlatform(otherSurface, PlatformId, otherRoot.scene);
        object result = DestroyRegisteredAt(Vector3.zero, 0.1f, PlatformId);

        Assert.That(Result<int>(result, "DestroyedBlockCount"), Is.EqualTo(1));
        Assert.That(intact.activeSelf, Is.False, "重复 ID 不替换已注册的平台。");
        Assert.That(otherIntact.activeSelf, Is.True, "拒绝注册的平台保持原状态。");
    }

    [Test]
    public void UnregisteringSceneRemovesItsPlatforms()
    {
        var intact = AddCube(Vector3.zero);
        Invoke("Rebuild");
        EnsureDestructionService();
        RegisterPlatform(surface, PlatformId, root.scene);
        destructionType.GetMethod("UnregisterScene", BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(destruction, new object[] { root.scene });

        object removed = DestroyRegisteredAt(Vector3.zero, 0.1f, PlatformId);
        Assert.That(Result<Vector3?>(removed, "HitPoint"), Is.Null);
        Assert.That(intact.activeSelf, Is.True, "移除场景注册后不再结算其中的平台。");
    }

    [Test]
    public void PrefabStageBakePreservesAuthoringSources()
    {
        const string authoringPath =
            "Assets/Tests/Editor/PlatformOptimization/StageBake_Authoring.prefab";
        const string runtimePath = "Assets/Tests/Editor/PlatformOptimization/StageBake.prefab";
        var beforeAssets = new HashSet<string>(AssetDatabase.FindAssets("t:Mesh",
            new[] { "Assets/Materials/MinecraftClassic/Generated" }).Select(AssetDatabase.GUIDToAssetPath));
        try
        {
            AddCube(Vector3.zero);
            var rejected = AddCube(Vector3.right * 2f);
            rejected.GetComponent<MeshRenderer>().sharedMaterial = null;
            const string materialPath =
                "Assets/Tests/Editor/PlatformOptimization/StageBakeMaterial.mat";
            AssetDatabase.DeleteAsset(materialPath);
            var prefabMaterial = new Material(material);
            AssetDatabase.CreateAsset(prefabMaterial, materialPath);
            root.GetComponentInChildren<MeshRenderer>().sharedMaterial = prefabMaterial;
            PrefabUtility.SaveAsPrefabAsset(root, authoringPath);
            var stage = PrefabStageUtility.OpenPrefab(authoringPath);
            var stageSurface = stage.prefabContentsRoot.GetComponent(surfaceType);
            Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
            baker.GetMethod("BakeContext", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { new MenuCommand(stageSurface) });
            Assert.That(stage.prefabContentsRoot.GetComponentsInChildren<MeshFilter>(true)
                .Count(IsIntactFilter), Is.EqualTo(2));
            var runtime = AssetDatabase.LoadAssetAtPath<GameObject>(runtimePath);
            Assert.That(runtime, Is.Not.Null);
            var savedSurface = runtime.GetComponent(surfaceType);
            var savedState = new SerializedObject(savedSurface);
            Assert.That(savedState.FindProperty("surfaceRoot").objectReferenceValue,
                Is.EqualTo(runtime.transform.Find("CombinedSurface")));
            Assert.That(savedState.FindProperty("collisionRoot").objectReferenceValue,
                Is.EqualTo(runtime.transform.Find("CombinedCollision")));
            Assert.That(surfaceType.GetProperty("HasBakedSurface").GetValue(savedSurface), Is.True);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(runtime);
            serviceObjects.Add(instance);
            var instanceSurface = instance.GetComponent(surfaceType);
            surfaceType.GetMethod("UseBakedSurface").Invoke(instanceSurface, null);
            Assert.That(surfaceType.GetProperty("RenderedTriangleCount").GetValue(instanceSurface), Is.EqualTo(12));
            Assert.That(surfaceType.GetProperty("CollisionColliderCount").GetValue(instanceSurface), Is.EqualTo(1));
            var retainedSources = runtime.GetComponentsInChildren<MeshFilter>(true)
                .Where(IsIntactFilter).ToArray();
            Assert.That(retainedSources.Length, Is.EqualTo(1), "运行资源仅剥离实际进入烘焙数据的源。");
            Assert.That(retainedSources[0].transform.localPosition, Is.EqualTo(Vector3.right * 2f));
            Assert.That(retainedSources[0].GetComponent<MeshRenderer>().sharedMaterial, Is.Null);
            Assert.That(retainedSources[0].GetComponent<MeshRenderer>().forceRenderingOff, Is.False);
            Assert.That(retainedSources[0].GetComponent<BoxCollider>().enabled, Is.True);
        }
        finally
        {
            StageUtility.GoToMainStage();
            AssetDatabase.DeleteAsset(authoringPath);
            AssetDatabase.DeleteAsset(runtimePath);
            AssetDatabase.DeleteAsset(
                "Assets/Tests/Editor/PlatformOptimization/StageBakeMaterial.mat");
            var generatedPaths = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Mesh",
                         new[] { "Assets/Materials/MinecraftClassic/Generated" }))
                generatedPaths.Add(AssetDatabase.GUIDToAssetPath(guid));
            foreach (string path in generatedPaths)
                if (!beforeAssets.Contains(path))
                    AssetDatabase.DeleteAsset(path);
        }
    }

    [Test]
    public void SameNamedPrefabsKeepIndependentBakedMeshes()
    {
        const string testFolder = "Assets/Tests/Editor/PlatformOptimization";
        string[] folders = { testFolder + "/BakeIsolationA", testFolder + "/BakeIsolationB" };
        var generatedPaths = new HashSet<string>();
        try
        {
            AddCube(Vector3.zero);
            const string materialPath =
                testFolder + "/BakeIsolationMaterial.mat";
            AssetDatabase.DeleteAsset(materialPath);
            var prefabMaterial = new Material(material);
            AssetDatabase.CreateAsset(prefabMaterial, materialPath);
            root.GetComponentInChildren<MeshRenderer>().sharedMaterial = prefabMaterial;
            Type baker = Type.GetType("VoxelPlatformRendererBaker, Assembly-CSharp-Editor");
            Mesh firstMesh = null;
            string firstPath = null;
            foreach (string folder in folders)
            {
                AssetDatabase.CreateFolder(testFolder, System.IO.Path.GetFileName(folder));
                string runtimePath = folder + "/BakeIsolation.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, folder + "/BakeIsolation_Authoring.prefab");
                baker.GetMethod("BakePrefab").Invoke(null, new object[] { runtimePath });
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(runtimePath);
                Assert.That(prefab, Is.Not.Null, runtimePath + " 应生成运行版 Prefab。");
                var combinedSurface = prefab.transform.Find("CombinedSurface");
                Assert.That(combinedSurface, Is.Not.Null, runtimePath + " 应包含合并视觉根节点。");
                Mesh mesh = combinedSurface.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                string path = AssetDatabase.GetAssetPath(mesh);
                generatedPaths.Add(path);
                if (firstMesh == null && firstPath == null)
                {
                    firstMesh = mesh;
                    firstPath = path;
                    continue;
                }
                Assert.That(firstMesh, Is.Not.Null);
                Assert.That(path, Is.Not.EqualTo(firstPath));
                Assert.That(firstMesh.triangles.Length, Is.EqualTo(36));
            }
        }
        finally
        {
            foreach (string folder in folders) AssetDatabase.DeleteAsset(folder);
            AssetDatabase.DeleteAsset(testFolder + "/BakeIsolationMaterial.mat");
            foreach (string path in generatedPaths) AssetDatabase.DeleteAsset(path);
        }
    }

    private GameObject AddCube(Vector3 position)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Intact";
        cube.transform.SetParent(root.transform, false);
        cube.transform.localPosition = position;
        cube.GetComponent<MeshRenderer>().sharedMaterial = material;
        return cube;
    }

    private GameObject AddCubeWithFragments(Vector3 position)
    {
        var container = new GameObject("Cube");
        container.transform.SetParent(root.transform, false);
        container.transform.localPosition = position;

        var intact = GameObject.CreatePrimitive(PrimitiveType.Cube);
        intact.name = "Intact";
        intact.transform.SetParent(container.transform, false);
        intact.GetComponent<MeshRenderer>().sharedMaterial = material;

        var fragments = new GameObject("Fragments");
        fragments.transform.SetParent(container.transform, false);
        fragments.SetActive(false);
        var node = GameObject.CreatePrimitive(PrimitiveType.Cube);
        node.name = "Node_000";
        node.transform.SetParent(fragments.transform, false);
        node.GetComponent<MeshRenderer>().sharedMaterial = material;
        return intact;
    }

    private GameObject AddEditableRegion(Vector3 position)
    {
        Type exclusionType = Type.GetType(
            "Core.Scripts.VoxelPlatform.Baking.VoxelPlatformBakeExclusion, Assembly-CSharp");
        Assert.That(exclusionType, Is.Not.Null, "可编辑区域需要显式排除烘焙的标记。");
        var group = new GameObject("CenterDisk");
        group.transform.SetParent(root.transform, false);
        group.AddComponent(exclusionType);
        AddCube(position).transform.SetParent(group.transform, false);
        return group;
    }

    private static bool IsIntactFilter(MeshFilter filter) => filter.name == "Intact";

    private static bool IsConvexCollider(MeshCollider collider) => collider.convex;

    private static Mesh SharedMeshOf(MeshFilter filter) => filter.sharedMesh;

    private static bool IsMeshPresent(Mesh mesh) => mesh != null;

    private static bool IsComponentField(FieldInfo field) =>
        typeof(Component).IsAssignableFrom(field.FieldType);

    private static bool IsFragmentsNode(Transform child) => child.name == "Node_000";

    private static bool IsFragmentsRuntime(Transform child) => child.name == "FragmentsRuntime";

    private static bool IsInactive(GameObject block) => !block.activeSelf;

    private static bool HitsFromAbove(MeshCollider candidate) =>
        candidate.Raycast(new Ray(new Vector3(0, 3, 0), Vector3.down), out _, 10);

    private void BakePlatformWithoutSource()
    {
        BakePlatform();
    }

    private void ClearRuntimeState()
    {
        runtimeClearMethod.Invoke(runtimeClearTarget, null);
    }

    private Mesh[] BakePlatform()
    {
        return BakePlatform(surface);
    }

    // 烘焙入口位于编辑器程序集：运行程序集只负责加载烘焙数据。
    private Mesh[] BakePlatform(Component platform)
    {
        Type baking = Type.GetType(
            "Core.Scripts.VoxelPlatform.Baking.VoxelPlatformBaking, Assembly-CSharp-Editor");
        Assert.That(baking, Is.Not.Null, "平台烘焙入口需要存在于编辑器程序集。");
        MethodInfo method = baking.GetMethod("Bake", BindingFlags.Public | BindingFlags.Static,
            null, new[] { surfaceType }, null);
        Assert.That(method, Is.Not.Null, "外表面应支持编辑器预生成。");
        return (Mesh[])method.Invoke(null, new object[] { platform });
    }

    private int BakedBlockCount()
    {
        return ((System.Collections.ICollection)surfaceType.GetField("bakedBlocks",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(surface)).Count;
    }

    private object GetRuntime()
    {
        var runtimeField = surfaceType.GetField("runtime", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return runtimeField.GetValue(surface);
    }

    private void Invoke(string method)
    {
        surfaceType.GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(surface, null);
    }

    private void InvokeRuntime(string method)
    {
        object runtime = GetRuntime();
        runtime.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance).Invoke(runtime, null);
    }

    private object DestroyAt(Vector3 triggerPoint, float radius)
    {
        EnsureDestructionService();
        return DestroyRegisteredAt(root.transform.InverseTransformPoint(triggerPoint), radius, PlatformId);
    }

    private object DestroyRegisteredAt(Vector3 platformLocalPosition, float radius, int platformId)
    {
        MethodInfo method = destructionType.GetMethod("DestroyAt", BindingFlags.Public | BindingFlags.Instance,
            null, new[] { typeof(Vector3), typeof(float), typeof(int) }, null);
        Assert.That(method, Is.Not.Null, "触发点攻击入口应按位置和半径结算。");
        return method.Invoke(destruction, new object[] { platformLocalPosition, radius, platformId });
    }

    private object DestroyFromRay(Ray ray, float maxDistance, int layerMask, float radius)
    {
        return DestroyFromRay(ray, maxDistance, layerMask, null, radius);
    }

    private object DestroyFromRay(Ray ray, float maxDistance, int layerMask, Transform ignoredRoot, float radius)
    {
        EnsureDestructionService();
        // 生产路径的忽略根节点来自角色根节点，恒非空；用例不关心该节点时用破坏服务自身的节点占位。
        ignoredRoot ??= destruction.transform;
        MethodInfo method = destructionType.GetMethod("DestroyFromRay", BindingFlags.Public | BindingFlags.Instance,
            null, new[] { typeof(Ray), typeof(float), typeof(int), typeof(Transform), typeof(float) }, null);
        Assert.That(method, Is.Not.Null, "Ray 攻击入口应在接口内完成命中筛选。");
        return method.Invoke(destruction, new object[] { ray, maxDistance, layerMask, ignoredRoot, radius });
    }

    private void EnsureDestructionService()
    {
        if (!destruction)
        {
            var managerObject = new GameObject("PlatformManagerUnderTest");
            managerObject.SetActive(false);
            serviceObjects.Add(managerObject);
            Component manager = managerObject.AddComponent(Type.GetType(
                "Core.Scripts.VoxelPlatform.VoxelPlatformManager, Assembly-CSharp"));
            managerObject.SetActive(true);
            InitializeSingleton(manager);

            registerEvent = CreateEvent("PlatformRegisterEventSO");
            var destructionObject = new GameObject("DestructionUnderTest");
            destructionObject.SetActive(false);
            serviceObjects.Add(destructionObject);
            destruction = destructionObject.AddComponent(destructionType);
            SetField(destruction, "platformRegisterEvent", registerEvent);
            destructionObject.SetActive(true);
            InitializeSingleton(destruction);
        }

        RegisterPlatform(surface, PlatformId, root.scene);
    }

    private void RegisterPlatform(Component platform, int platformId, Scene scene)
    {
        registerEvent.GetType().GetMethod("RaisePlatformRegistration").Invoke(registerEvent,
            new object[] { platform, platformId, scene });
    }

    private static void InitializeSingleton(Component component)
    {
        PropertyInfo instance = component.GetType().GetProperty("Instance",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
        if (!ReferenceEquals(instance.GetValue(null), component))
            component.GetType().GetMethod("Awake", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(component, null);
    }

    private ScriptableObject CreateEvent(string name)
    {
        var asset = ScriptableObject.CreateInstance(Type.GetType("Core.Scripts.SO." + name + ", Assembly-CSharp"));
        serviceObjects.Add(asset);
        return asset;
    }

    private class DestructionCounter
    {
        public int Count { get; private set; }
        public void Record<T>(T request) => Count++;
    }

    private static T Result<T>(object result, string propertyName)
    {
        Assert.That(result, Is.Not.Null);
        PropertyInfo property = result.GetType().GetProperty(propertyName,
            BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, $"AttackResult 缺少 {propertyName}。");
        return (T)property.GetValue(result);
    }

    private static void SetField(Component component, string fieldName, object value)
    {
        FieldInfo field = component.GetType().GetField(fieldName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"测试需要设置 {fieldName}。");
        field.SetValue(component, value);
    }

    private int Triangles()
    {
        return (int)surfaceType.GetProperty("RenderedTriangleCount").GetValue(surface);
    }
}
