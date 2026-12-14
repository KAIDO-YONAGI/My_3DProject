using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class AttackServiceBehaviourTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int PlatformId = 97;
    private readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();
    private Mouse mouse;
    private Component attack;
    private ScriptableObject gameStart;
    private ScriptableObject presentation;
    private EventCounter counter;
    private GameObject intact;
    private object previousTransport;
    private bool previousServerListen;
    private bool hostStarted;
    private EventInfo diagnosticsEvent;
    private Delegate diagnosticsHandler;
    // 日志回调收集的告警文本。
    private List<string> attackWarnings;

    [SetUp]
    public void SetUp()
    {
        mouse = InputSystem.AddDevice<Mouse>();
        GameObject statsObject = CreateObject("AttackTestStats");
        Component stats = statsObject.AddComponent(RuntimeType("Core.Scripts.Character.Stats.StatsManager"));
        ScriptableObject statsConfig = ScriptableObject.CreateInstance(RuntimeType("Core.Scripts.SO.Player.PlayerStatsSO"));
        objects.Add(statsConfig);
        SetField(stats, "statsConfig", statsConfig);
        SetField(stats, "healthChangedEvent", CreateEvent("SO.Common.VoidEventSO"));
        SetField(stats, "statsChangedEvent", CreateEvent("SO.Common.VoidEventSO"));
        statsObject.SetActive(true);
        GameObject managerObject = CreateObject("AttackTestPlatformManager");
        managerObject.AddComponent(RuntimeType("Core.Scripts.VoxelPlatform.VoxelPlatformManager"));
        managerObject.SetActive(true);
        ScriptableObject registration = CreateEvent("SO.Platform.PlatformRegisterEventSO");
        GameObject destructionObject = CreateObject("AttackTestDestruction");
        Component destruction = destructionObject.AddComponent(RuntimeType(
            "Core.Scripts.VoxelPlatform.Destruction.VoxelPlatformDestruction"));
        SetField(destruction, "platformRegisterEvent", registration);
        SetField(destruction, "destructionRadius", 0.2f);
        destructionObject.SetActive(true);

        GameObject platform = CreateObject("AttackTestPlatform");
        platform.transform.position = new Vector3(10000f, 10000f, 10000f);
        intact = GameObject.CreatePrimitive(PrimitiveType.Cube);
        intact.name = "Intact";
        intact.transform.SetParent(platform.transform, false);
        Component surface = platform.AddComponent(RuntimeType("Core.Scripts.VoxelPlatform.VoxelPlatformRenderer"));
        platform.SetActive(true);
        Invoke(surface, "Rebuild");
        Invoke(registration, "RaisePlatformRegistration", surface, PlatformId, platform.scene);

        gameStart = CreateEvent("SO.Common.VoidEventSO");
        ScriptableObject retry = CreateEvent("SO.Common.VoidEventSO");
        presentation = CreateEvent("SO.Platform.DestructionEventSO");
        counter = new EventCounter { Source = intact };
        EventInfo presentationEvent = presentation.GetType().GetEvent("DestructionEvent");
        presentationEvent.AddEventHandler(presentation, Delegate.CreateDelegate(
            presentationEvent.EventHandlerType, counter,
            typeof(EventCounter).GetMethod("Record").MakeGenericMethod(
                presentationEvent.EventHandlerType.GetGenericArguments()[0])));

        GameObject player = CreateObject("AttackTestPlayer");
        player.transform.position = platform.transform.position + Vector3.up * 3f;
        player.transform.forward = Vector3.down;
        attack = player.AddComponent(RuntimeType("Core.Scripts.Gameplay.Interactions.Attack"));
        SetField(attack, "aimSource", player.transform);
        SetField(attack, "playerRoot", player.transform);
        SetField(attack, "gameStartEventSO", gameStart);
        SetField(attack, "retryEventSO", retry);
        SetField(attack, "destructionEventSO", presentation);
        player.SetActive(true);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (diagnosticsHandler != null)
        {
            diagnosticsEvent.RemoveEventHandler(null, diagnosticsHandler);
            diagnosticsHandler = null;
        }
        if (attack) ((Behaviour)attack).enabled = false;
        StopHost();
        for (int index = objects.Count - 1; index >= 0; index--)
            if (objects[index]) UnityEngine.Object.DestroyImmediate(objects[index]);
        objects.Clear();
        if (mouse != null) InputSystem.RemoveDevice(mouse);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    [Test]
    public void InputAttackPublishesOnePacketAfterSynchronousLocalDestruction()
    {
        object input = Field(attack, "input");
        Invoke(input, "HasMoveInput");
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
        InputSystem.Update();
        Invoke(attack, "Update");
        Assert.That(counter.Count, Is.Zero);
        Assert.That(intact.activeSelf, Is.True, "拒绝状态保留本地方块。");
        Invoke(gameStart, "OnEventRaised");
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Locked), "攻击输入要求真实光标锁定。");

        Invoke(attack, "Update");

        Assert.That(intact.activeSelf, Is.False);
        Assert.That(counter.Count, Is.EqualTo(1));
        Assert.That(counter.ObservedDestroyedBlock, Is.True, "表现事件订阅者看到同步完成的破坏状态。");
        Assert.That(Packet<int>("PlatformId"), Is.EqualTo(PlatformId));
        Assert.That(Packet<float>("Radius"), Is.EqualTo(0.2f));
        Assert.That(Packet<int>("Damage"), Is.EqualTo(1));
        Assert.That(Packet<Vector3Int>("PlatformLocalBlockKey"), Is.EqualTo(Vector3Int.zero));
        Assert.That(Packet<Vector3>("PlatformLocalPosition").y, Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(Field(counter.Last, "AttackType").ToString(), Is.EqualTo("Explosion"));
    }

    [Test]
    public void RangeMultiplierFlowsIntoDestructionAndThePresentationPacket()
    {
        object stats = RuntimeType("Core.Scripts.Character.Stats.StatsManager").BaseType.GetProperty("RequiredInstance").GetValue(null);
        Invoke(stats, "MultiplyAttackRange", 1.5f);
        Invoke(stats, "AddAttackRange", 0.5f);
        Invoke(Field(attack, "input"), "HasMoveInput");
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
        InputSystem.Update();
        Invoke(gameStart, "OnEventRaised");
        Cursor.lockState = CursorLockMode.Locked;
        Invoke(attack, "Update");
        Assert.That(intact.activeSelf, Is.False);
        Assert.That(counter.Count, Is.EqualTo(1));
        Assert.That(Packet<float>("Radius"), Is.EqualTo(0.4f).Within(0.0001f));
    }

    [Test]
    public void DirectAttackReturnsBeforeAnyPresentationPacketIsPublished()
    {
        object result = Invoke(attack, "AttackFromCrosshair");

        Assert.That(intact.activeSelf, Is.False);
        Assert.That((int)result.GetType().GetProperty("DestroyedBlockCount").GetValue(result), Is.EqualTo(1));
        Assert.That(counter.Count, Is.Zero);
    }

    [Test]
    public void ConnectedClientBeforeReadyKeepsLocalDestructionAndPresentation()
    {
        object identity = StartHostWithAttackPlayer();
        Type client = MirrorType("NetworkClient");
        object serverConnection = StaticProperty(MirrorType("NetworkServer"), "localConnection");
        object pendingMessages = Field(serverConnection, "queue");
        int queuedBeforeAttack = (int)pendingMessages.GetType().GetProperty("Count").GetValue(pendingMessages);
        client.GetField("ready").SetValue(null, false);
        Assert.That((bool)StaticProperty(client, "isConnected"), Is.True);
        Assert.That((bool)client.GetField("ready").GetValue(null), Is.False);
        Assert.That(StaticProperty(client, "localPlayer"), Is.SameAs(identity));
        Assert.That((bool)identity.GetType().GetProperty("isLocalPlayer").GetValue(identity), Is.True);

        object network = Field(attack, "network");
        Invoke(Field(attack, "input"), "HasMoveInput");
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
        InputSystem.Update();
        Invoke(gameStart, "OnEventRaised");
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Locked));
        attackWarnings = new List<string>();
        Application.logMessageReceived += RecordWarning;
        try
        {
            Invoke(attack, "Update");
        }
        finally
        {
            Application.logMessageReceived -= RecordWarning;
        }

        Assert.That(intact.activeSelf, Is.False);
        Assert.That(counter.Count, Is.EqualTo(1));
        Assert.That(counter.ObservedDestroyedBlock, Is.True);
        Assert.That(Packet<int>("PlatformId"), Is.EqualTo(PlatformId));
        Assert.That(Packet<float>("Radius"), Is.EqualTo(0.2f));
        Assert.That((int)pendingMessages.GetType().GetProperty("Count").GetValue(pendingMessages),
            Is.EqualTo(queuedBeforeAttack), "未 Ready 的输入攻击不向服务器追加命令。");
        Assert.That(attackWarnings, Is.Empty, "网络桥接器在未 Ready 时跳过 Command 调用。");
        Assert.That(Field(network, "cachedLocalPlayer"), Is.SameAs(identity),
            "未 Ready 时仍按原检查点刷新本地玩家缓存。");
        Assert.That(Field(network, "_destructionSync"), Is.Not.Null);
    }

    [Test]
    public void NetworkBridgePreservesSendAndIdentityCacheCheckpoints()
    {
        object firstIdentity = StartHostWithAttackPlayer();
        Type client = MirrorType("NetworkClient");
        Type server = MirrorType("NetworkServer");
        object connection = StaticProperty(server, "localConnection");
        object bridge = Field(attack, "network");
        object request = Activator.CreateInstance(RuntimeType("Core.Scripts.SO.Platform.AttackRequestPack"));
        object observer = Activator.CreateInstance(MirrorType("NetworkConnectionToClient"),
            new object[] { 1, "localhost" });
        SetField(observer, "isAuthenticated", true);
        Assert.That((bool)server.GetMethod("AddConnection").Invoke(null, new[] { observer }), Is.True);
        server.GetMethod("SetClientReady").Invoke(null, new[] { observer });
        server.GetMethod("RebuildObservers").Invoke(null, new[] { firstIdentity, (object)true });
        NetworkMessageCounter messages = ObserveNetworkMessages();

        Invoke(bridge, "SubmitNetworkAttack", request);

        Assert.That(Field(bridge, "cachedLocalPlayer"), Is.SameAs(firstIdentity));
        Assert.That(Field(bridge, "_destructionSync"),
            Is.SameAs(attack.GetComponent(RuntimeType("Core.Scripts.Networking.Sync.DestructionSync"))));
        Assert.That(messages.RpcCount, Is.EqualTo(1), "Host 的一次提交同步转发一个 RPC。");
        Assert.That(messages.CommandCount, Is.Zero, "Host 直接执行 Command，不向本地服务器排队。");
        Assert.That(messages.LastRpcRecipients, Is.EqualTo(1), "RPC 仅发送给非 owner 观察连接。");
        Assert.That(Field(messages.LastRpc, "netId"),
            Is.EqualTo(firstIdentity.GetType().GetProperty("netId").GetValue(firstIdentity)));

        GameObject replacement = CreateObject("ReplacementLocalPlayer");
        Component replacementIdentity = replacement.AddComponent(MirrorType("NetworkIdentity"));
        Component replacementDestruction = replacement.AddComponent(RuntimeType("Core.Scripts.Networking.Sync.DestructionSync"));
        SetField(replacementDestruction, "destructionEvent", presentation);
        SetField(replacementDestruction, "barrel", CreateBarrel());
        replacement.SetActive(true);
        MethodInfo replacePlayer = server.GetMethod("ReplacePlayerForConnection", new[]
        {
            MirrorType("NetworkConnectionToClient"), typeof(GameObject), typeof(bool)
        });
        Assert.That((bool)replacePlayer.Invoke(null, new object[] { connection, replacement, false }), Is.True);
        client.GetField("ready").SetValue(null, false);

        Invoke(bridge, "SubmitNetworkAttack", request);

        Assert.That(StaticProperty(client, "localPlayer"), Is.SameAs(replacementIdentity));
        Assert.That(Field(bridge, "cachedLocalPlayer"), Is.SameAs(replacementIdentity));
        Assert.That(Field(bridge, "_destructionSync"), Is.SameAs(replacementDestruction));
        Assert.That(messages.RpcCount, Is.EqualTo(1), "身份替换后的未 Ready 提交刷新缓存并跳过发送。");
        Assert.That(messages.CommandCount, Is.Zero);

        client.GetMethod("Disconnect").Invoke(null, null);
        Assert.That((bool)StaticProperty(client, "isConnected"), Is.False);
        Invoke(bridge, "SubmitNetworkAttack", request);
        Assert.That(Field(bridge, "cachedLocalPlayer"), Is.Null);
        Assert.That(Field(bridge, "_destructionSync"), Is.Null);
        Assert.That(messages.RpcCount, Is.EqualTo(1));
        Assert.That(messages.CommandCount, Is.Zero);
        Assert.That(counter.Count, Is.Zero, "网络桥接器不发布本地表现事件。");
    }

    [Test]
    public void EnemyArrowTracksFeetFromBelowAndHidesAboveOrBehindTheCamera()
    {
        CharacterController localController = attack.gameObject.AddComponent<CharacterController>();
        localController.center = Vector3.up;
        localController.height = 2f;
        StartHostWithAttackPlayer();
        GameObject enemy = CreateObject("TrackedEnemy");
        enemy.transform.position = attack.transform.position + Vector3.up * 5f;
        enemy.AddComponent(MirrorType("NetworkIdentity"));
        CharacterController enemyController = enemy.AddComponent<CharacterController>();
        enemyController.center = Vector3.up;
        enemyController.height = 2f;
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.transform.SetParent(enemy.transform, false);
        Renderer renderer = visual.GetComponent<Renderer>();
        Component tracker = enemy.AddComponent(RuntimeType(
            "Core.Scripts.Networking.CharacterPresentation.EnemyFootTracker"));
        SetField(tracker, "arrowVisual", visual.transform);
        SetField(tracker, "arrowRenderer", renderer);
        GameObject cameraObject = CreateObject("TrackingCamera");
        cameraObject.tag = "MainCamera";
        UnityEngine.Camera camera = cameraObject.AddComponent<UnityEngine.Camera>();
        camera.transform.position = attack.transform.position + new Vector3(0f, 1f, -8f);
        camera.transform.LookAt(enemy.transform.position);
        cameraObject.SetActive(true);
        enemy.SetActive(true);
        Physics.SyncTransforms();

        Invoke(tracker, "LateUpdate");

        Assert.That(renderer.enabled, Is.True);
        Vector3 feet = (Vector3)tracker.GetType().GetMethod("FeetPosition").Invoke(null,
            new object[] { enemyController });
        Vector3 tip = camera.WorldToViewportPoint(visual.transform.position);
        Vector3 projectedFeet = camera.WorldToViewportPoint(feet);
        Assert.That(tip.x, Is.EqualTo(projectedFeet.x).Within(0.001f));
        Assert.That(tip.y, Is.LessThan(projectedFeet.y));

        enemyController.enabled = false;
        enemy.transform.position = attack.transform.position - Vector3.up * 3f;
        enemyController.enabled = true;
        Physics.SyncTransforms();
        Invoke(tracker, "LateUpdate");
        Assert.That(renderer.enabled, Is.False);

        enemyController.enabled = false;
        enemy.transform.position = attack.transform.position + Vector3.up * 5f;
        enemyController.enabled = true;
        camera.transform.rotation = Quaternion.LookRotation(camera.transform.position - enemy.transform.position);
        Physics.SyncTransforms();
        Invoke(tracker, "LateUpdate");
        Assert.That(renderer.enabled, Is.False);
    }

    private NetworkMessageCounter ObserveNetworkMessages()
    {
        var messages = new NetworkMessageCounter();
        diagnosticsEvent = MirrorType("NetworkDiagnostics").GetEvent("OutMessageEvent");
        diagnosticsHandler = Delegate.CreateDelegate(diagnosticsEvent.EventHandlerType, messages,
            typeof(NetworkMessageCounter).GetMethod("Record").MakeGenericMethod(
                diagnosticsEvent.EventHandlerType.GetGenericArguments()[0]));
        diagnosticsEvent.AddEventHandler(null, diagnosticsHandler);
        return messages;
    }

    private object StartHostWithAttackPlayer()
    {
        Type client = MirrorType("NetworkClient");
        Type server = MirrorType("NetworkServer");
        Assert.That((bool)StaticProperty(client, "active"), Is.False);
        Assert.That((bool)StaticProperty(server, "active"), Is.False);
        Type transportType = MirrorType("Transport");
        previousTransport = transportType.GetField("active").GetValue(null);
        previousServerListen = (bool)server.GetField("listen").GetValue(null);
        GameObject transportObject = CreateObject("AttackTestHostTransport");
        Component transport = transportObject.AddComponent(Type.GetType("Mirror.TelepathyTransport, Mirror.Transports", true));
        transportObject.SetActive(true);
        transportType.GetField("active").SetValue(null, transport);
        hostStarted = true;
        server.GetField("listen").SetValue(null, false);
        server.GetMethod("Listen").Invoke(null, new object[] { 1 });
        client.GetMethod("ConnectHost").Invoke(null, null);
        Assert.That((bool)client.GetMethod("Ready").Invoke(null, null), Is.True);

        GameObject player = attack.gameObject;
        player.SetActive(false);
        Component identity = player.AddComponent(MirrorType("NetworkIdentity"));
        Component networkDestruction = player.AddComponent(RuntimeType("Core.Scripts.Networking.Sync.DestructionSync"));
        SetField(networkDestruction, "destructionEvent", presentation);
        SetField(networkDestruction, "barrel", CreateBarrel());
        player.SetActive(true);
        Invoke(attack, "Bind", player.transform, player.transform);
        object connection = StaticProperty(server, "localConnection");
        MethodInfo addPlayer = server.GetMethod("AddPlayerForConnection", new[]
        {
            MirrorType("NetworkConnectionToClient"), typeof(GameObject)
        });
        Assert.That((bool)addPlayer.Invoke(null, new[] { connection, player }), Is.True);
        return identity;
    }

    /// <summary>创建独立油桶模板，避免测试依赖玩法场景的资源装配。</summary>
    /// <returns>含运动学刚体和胶囊触发器引用的投掷配置。</returns>
    private ScriptableObject CreateBarrel()
    {
        var item = CreateEvent("SO.Item.ThrowableItemSO");
        var root = CreateObject("TestBarrel");
        // 模板保留激活状态以便克隆，将其移出测试区域以免参与接触。
        root.transform.position = Vector3.one * 20000;
        var shape = root.AddComponent<CapsuleCollider>();
        shape.isTrigger = true;
        shape.radius = 0.32f;
        shape.height = 1f;
        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        root.SetActive(true);
        SetField(item, "projectilePrefab", shape);
        return item;
    }

    /// <summary>模拟三个数字键及左键，检查投掷消耗、范围快照和普通攻击互斥。</summary>
    [Test]
    public void NumberKeysSelectAndThrowWithoutCrosshairAttack()
    {
        var item = CreateBarrel();
        var config = CreateEvent("SO.Item.InventoryConfigSO");
        var slots = Array.CreateInstance(RuntimeType("Core.Scripts.Gameplay.Inventory.InventorySlotState"), 3);
        SetField(config, "hotbarSlots", slots);
        var lootEvent = CreateEvent("SO.Item.LootEventSO");
        var template = CreateObject("Drop").AddComponent(RuntimeType("Core.Scripts.Gameplay.Inventory.Loot"));
        SetField(template, "lootEvent", lootEvent);
        var root = CreateObject("Hotbar");
        var inventory = root.AddComponent(RuntimeType("Core.Scripts.Gameplay.Inventory.InventoryManager"));
        SetField(inventory, "inventoryConfig", config);
        SetField(inventory, "lootEvent", lootEvent);
        SetField(inventory, "inventoryChangedEvent", CreateEvent("SO.Common.VoidEventSO"));
        SetField(inventory, "feedbackEvent", CreateEvent("SO.Effects.FeedbackEventSO"));
        SetField(inventory, "lootPrefab", template);
        root.SetActive(true);
        Invoke(inventory, "AddItem", item, 3);
        // 临时数值模板中生命上限为零，需要先建立存活角色才能读取快捷键。
        var stats = UnityEngine.Object.FindObjectOfType(RuntimeType("Core.Scripts.Character.Stats.StatsManager"));
        Invoke(stats, "UpdateMaxHealth", 10);
        Invoke(stats, "UpdateHealth", 10);
        Invoke(gameStart, "OnEventRaised");
        Cursor.lockState = CursorLockMode.Locked;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            // 首次更新创建动作表，并记录光标锁定状态，后续输入走正常的玩家入口。
            Invoke(attack, "Update");
            var keys = new[] { Key.Digit1, Key.Digit2, Key.Digit3 };
            for (int i = 0; i < keys.Length; i++)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys[i]));
                InputSystem.Update();
                Invoke(attack, "Update");
                Assert.AreEqual(i, inventory.GetType().GetProperty("SelectedSlot").GetValue(inventory));
            }
            Invoke(stats, "MultiplyAttackRange", 2f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left, true));
            InputSystem.Update();
            Invoke(attack, "Update");
            var flight = (Component)UnityEngine.Object.FindObjectOfType(RuntimeType("Core.Scripts.Gameplay.Interactions.BarrelFlight"));
            Assert.IsNotNull(flight);
            objects.Add(flight.gameObject);
            Invoke(stats, "MultiplyAttackRange", 2f);
            Assert.AreEqual(3f, Field(flight, "radius"));
            Assert.AreEqual(0, Field(Invoke(inventory, "GetSlot", 2), "quantity"));
            Assert.AreEqual(-1, inventory.GetType().GetProperty("SelectedSlot").GetValue(inventory));
            // 同一按键若又走普通准心攻击，脚下方块会立即消失并产生表现事件。
            Assert.IsTrue(intact.activeSelf);
            Assert.Zero(counter.Count);
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
        }
    }

    /// <summary>验证高速油桶在平台各面仅结算一次，且表现位置落在表面。</summary>
    /// <param name="face">正一表示上面，负一表示下面，零表示侧面。</param>
    [TestCase(1)]
    [TestCase(-1)]
    [TestCase(0)]
    public void FlightPublishesOnceAtPlatformSurface(int face)
    {
        var item = CreateBarrel();
        Vector3 direction = face == 0 ? Vector3.right : Vector3.up * face;
        object launch = Invoke(attack, "Aim", item);
        Vector3 center = intact.transform.position;
        SetField(launch, "Origin", center + direction * 3);
        SetField(launch, "Velocity", -direction * 120f);
        SetField(launch, "Id", 72u);
        Type type = RuntimeType("Core.Scripts.Gameplay.Interactions.BarrelFlight");
        var flight = (Component)type.GetMethod("Spawn").Invoke(null,
            new object[] { item, launch, attack.transform, Field(attack, "network"), presentation, 0.4f });
        objects.Add(flight.gameObject);
        // 出手阶段只创建飞行实例，推进两个物理步检查重复结算。
        Assert.Zero(counter.Count);
        Invoke(flight, "FixedUpdate");
        Invoke(flight, "FixedUpdate");
        Assert.AreEqual(1, counter.Count);
        Assert.AreEqual(72u, Packet<uint>("ProjectileId"));
        Assert.IsTrue(Packet<bool>("HasPlatform"));
        Assert.AreEqual(PlatformId, Packet<int>("PlatformId"));
        Assert.That(Vector3.Dot(Packet<Vector3>("WorldHitPoint") - center, direction), Is.EqualTo(0.5f).Within(0.01f));
        Assert.IsFalse(intact.activeSelf);
    }

    /// <summary>验证命中普通实体只发布一次表面爆炸，保留平台完整状态。</summary>
    [Test]
    public void WallImpactHasNoPlatform()
    {
        var item = CreateBarrel();
        var wall = CreateObject("Wall");
        wall.transform.position = Vector3.one * 5000;
        wall.AddComponent<BoxCollider>();
        wall.SetActive(true);
        Physics.SyncTransforms();
        object launch = Invoke(attack, "Aim", item);
        SetField(launch, "Origin", wall.transform.position + Vector3.left * 2);
        SetField(launch, "Velocity", Vector3.right * 120);
        var type = RuntimeType("Core.Scripts.Gameplay.Interactions.BarrelFlight");
        var flight = (Component)type.GetMethod("Spawn").Invoke(null,
            new object[] { item, launch, attack.transform, Field(attack, "network"), presentation, 1f });
        objects.Add(flight.gameObject);
        Invoke(flight, "FixedUpdate");
        // 补发同一次触发，确认扫掠已完成结算时触发器不会重复播放。
        Invoke(flight, "OnTriggerEnter", wall.GetComponent<Collider>());
        Assert.AreEqual(1, counter.Count);
        Assert.IsFalse(Packet<bool>("HasPlatform"));
        Assert.That(Packet<Vector3>("WorldHitPoint").x, Is.EqualTo(4999.5f).Within(0.01f));
        Assert.IsTrue(intact.activeSelf);
    }

    /// <summary>验证观察端只响应命中包，即使平台缺失或重复收包也只播放一次。</summary>
    [Test]
    public void RemoteFlightIgnoresTriggersAndUsesPacketEvenWithoutPlatform()
    {
        var item = CreateBarrel();
        var root = CreateObject("Observer");
        root.AddComponent(MirrorType("NetworkIdentity"));
        var observer = root.AddComponent(RuntimeType("Core.Scripts.Networking.Sync.DestructionSync"));
        SetField(observer, "barrel", item);
        SetField(observer, "destructionEvent", presentation);
        object launch = Invoke(attack, "Aim", item);
        SetField(launch, "Id", 10u);
        SetField(launch, "LaunchTime", StaticProperty(MirrorType("NetworkTime"), "time"));
        Invoke(observer, "ReplayLaunch", launch);
        var flights = (System.Collections.IDictionary)Field(observer, "flights");
        var flight = (Component)flights[10u];
        objects.Add(flight.gameObject);
        Assert.IsFalse(flight.GetComponent<Collider>().enabled);
        Invoke(flight, "OnTriggerEnter", intact.GetComponent<Collider>());
        Assert.Zero(counter.Count);
        object hit = Activator.CreateInstance(RuntimeType("Core.Scripts.SO.Platform.AttackRequestPack"));
        SetField(hit, "AttackType", Field(launch, "AttackType"));
        SetField(hit, "ProjectileId", 10u);
        SetField(hit, "WorldHitPoint", Vector3.left);
        SetField(hit, "HasPlatform", true);
        // 指定未登记的平台，隔离方块复算与表现通知。
        SetField(hit, "PlatformId", 9876);
        Invoke(observer, "ReplayImpact", hit);
        Invoke(observer, "ReplayImpact", hit);
        Assert.Zero(flights.Count);
        Assert.AreEqual(1, counter.Count);
        Assert.AreEqual(Vector3.left, Packet<Vector3>("WorldHitPoint"));
        Assert.IsTrue(intact.activeSelf);
    }

    private void StopHost()
    {
        if (!hostStarted) return;
        try
        {
            MirrorType("NetworkClient").GetMethod("Shutdown").Invoke(null, null);
            MirrorType("NetworkServer").GetMethod("Shutdown").Invoke(null, null);
        }
        finally
        {
            MirrorType("Transport").GetField("active").SetValue(null, previousTransport);
            MirrorType("NetworkServer").GetField("listen").SetValue(null, previousServerListen);
            hostStarted = false;
        }
    }

    private void RecordWarning(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Warning) attackWarnings.Add(message);
    }

    private T Packet<T>(string name) => (T)Field(counter.Last, name);
    private GameObject CreateObject(string name)
    {
        var owner = new GameObject(name);
        owner.SetActive(false);
        objects.Add(owner);
        return owner;
    }
    private ScriptableObject CreateEvent(string name)
    {
        var asset = ScriptableObject.CreateInstance(RuntimeType("Core.Scripts." + name));
        objects.Add(asset);
        return asset;
    }
    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, Members).SetValue(target, value);
    private static object Field(object target, string name) =>
        target.GetType().GetField(name, Members).GetValue(target);
    private static object Invoke(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Members).Invoke(target, args);
    private static Type RuntimeType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static Type MirrorType(string name) => Type.GetType("Mirror." + name + ", Mirror", true);
    private static object StaticProperty(Type type, string name) =>
        type.GetProperty(name, BindingFlags.Static | BindingFlags.Public).GetValue(null);

    private class NetworkMessageCounter
    {
        public int CommandCount;
        public int RpcCount;
        public int LastRpcRecipients;
        public object LastRpc;
        public void Record<T>(T information)
        {
            object message = Field(information, "message");
            if (message.GetType().Name == "CommandMessage") CommandCount++;
            if (message.GetType().Name != "RpcMessage") return;
            RpcCount++;
            LastRpc = message;
            LastRpcRecipients = (int)Field(information, "count");
        }
    }

    private class EventCounter
    {
        public int Count;
        public object Last;
        public bool ObservedDestroyedBlock;
        public GameObject Source;
        public void Record<T>(T packet)
        {
            Count++;
            Last = packet;
            ObservedDestroyedBlock = !Source.activeSelf;
        }
    }
}
