using System;
using System.Text;
using Roll4d4.Klep.Core;
using Roll4d4.Klep.Unity;
using Roll4d4.Klep.Unity.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Roll4d4.Klep.ZombieTest
{
    /// <summary>
    /// Builds the visual zombie test from one checked-in scene component. The
    /// production behavior remains in the KLEP package; this class is demo only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPZombieTestBootstrap : MonoBehaviour
    {
        private const string GroundLayerName = "KLEPGround";
        private const string EntityLayerName = "KLEPEntity";
        private const int DemoTargetFrameRate = 15;

        private KLEPNeuronRunner zombieRunner;
        private KLEPZombieCognitionSource zombieCognitionSource;
        private KLEPGroundSensor zombieGroundSensor;
        private KLEPGroundEdgeSensor zombieEdgeSensor;
        private KLEPEnemySensor enemySensor;
        private KLEPZombieController zombieController;
        private KLEPNeuronRunner targetRunner;
        private KLEPZombieCognitionSource targetCognitionSource;
        private KLEPGroundSensor targetGroundSensor;
        private KLEPWasdInputSensor targetKeyboardSensor;
        private KLEPMouseAimInputSensor targetMouseSensor;
        private KLEPPlayerTargetController targetController;
        private KLEPEntityIdentity target;
        private Renderer targetRenderer;
        private bool didBuild;
        private bool timingOverrideApplied;
        private int previousTargetFrameRate;
        private int previousVSyncCount;

        private void Awake()
        {
            // The demo host advances both manual runners once per frame in a
            // declared order. The cap keeps each deterministic Tick visible
            // during an audit and is restored when Play Mode ends.
            previousTargetFrameRate = Application.targetFrameRate;
            previousVSyncCount = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = DemoTargetFrameRate;
            timingOverrideApplied = true;
            Build();
        }

        private void Update()
        {
            if (!didBuild)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            {
                SceneManager.LoadScene(gameObject.scene.name);
                return;
            }

            // Synchronize the prior frame's zombie movement before the target
            // samples Ground, then expose this frame's target movement to the
            // zombie sensor before its Tick. Neither runner's component order
            // participates in the world ordering.
            Physics.SyncTransforms();
            if (targetRunner != null && target != null && target.IsAlive)
            {
                targetRunner.TickOnce();
            }

            Physics.SyncTransforms();
            if (zombieRunner != null)
            {
                zombieRunner.TickOnce();
            }
        }

        private void OnDestroy()
        {
            if (!timingOverrideApplied)
            {
                return;
            }

            Application.targetFrameRate = previousTargetFrameRate;
            QualitySettings.vSyncCount = previousVSyncCount;
            timingOverrideApplied = false;
        }

        public void Build()
        {
            if (didBuild)
            {
                return;
            }

            int groundLayer = LayerMask.NameToLayer(GroundLayerName);
            int entityLayer = LayerMask.NameToLayer(EntityLayerName);
            if (groundLayer < 0 || entityLayer < 0)
            {
                throw new InvalidOperationException(
                    $"Zombie test requires layers '{GroundLayerName}' and " +
                    $"'{EntityLayerName}'. Run KLEP > Rebuild Zombie Test Scene.");
            }

            KLEPKeyAsset groundKey = LoadKey("Ground");
            KLEPKeyAsset enemyKey = LoadKey("EnemyDetected");
            KLEPKeyAsset moveTargetKey = LoadKey("MoveTarget");
            KLEPKeyAsset attackTargetKey = LoadKey("AttackTarget");
            KLEPKeyAsset edgeDangerKey = LoadKey("EdgeDanger");
            KLEPKeyAsset wanderDirectionKey = LoadKey("WanderDirection");
            KLEPKeyAsset wKey = LoadKey("W_Hold");
            KLEPKeyAsset aKey = LoadKey("A_Hold");
            KLEPKeyAsset sKey = LoadKey("S_Hold");
            KLEPKeyAsset dKey = LoadKey("D_Hold");
            KLEPKeyAsset mouseAimKey = LoadKey("MouseAim");

            CreateGround(groundLayer);
            Camera camera = CreateCameraAndLight();
            target = CreateTarget(
                entityLayer,
                groundLayer,
                groundKey,
                wKey,
                aKey,
                sKey,
                dKey,
                mouseAimKey,
                camera);
            CreateZombie(
                entityLayer,
                groundLayer,
                groundKey,
                enemyKey,
                moveTargetKey,
                attackTargetKey,
                edgeDangerKey,
                wanderDirectionKey);
            Physics.SyncTransforms();
            didBuild = true;
        }

        private static KLEPKeyAsset LoadKey(string resourceName)
        {
            KLEPKeyAsset key = Resources.Load<KLEPKeyAsset>(
                $"KLEPZombieTest/Keys/{resourceName}");
            if (key == null)
            {
                throw new InvalidOperationException(
                    $"Zombie test could not load Key asset '{resourceName}'.");
            }

            return key;
        }

        private static void CreateGround(int groundLayer)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "KLEP Ground";
            ground.layer = groundLayer;
            ground.transform.position = new Vector3(2.5f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(16f, 0.5f, 10f);
            SetColor(ground, new Color(0.18f, 0.24f, 0.18f));
        }

        private KLEPEntityIdentity CreateTarget(
            int entityLayer,
            int groundLayer,
            KLEPKeyAsset groundKey,
            KLEPKeyAsset wKey,
            KLEPKeyAsset aKey,
            KLEPKeyAsset sKey,
            KLEPKeyAsset dKey,
            KLEPKeyAsset mouseAimKey,
            Camera camera)
        {
            GameObject targetObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            targetObject.name = "Hostile Survivor";
            targetObject.SetActive(false);
            targetObject.layer = entityLayer;
            targetObject.transform.position = new Vector3(6f, 1f, 1f);
            targetRenderer = targetObject.GetComponent<Renderer>();
            SetColor(targetObject, new Color(0.8f, 0.12f, 0.1f));
            CreateFacingMarker(targetObject.transform);

            var identity = targetObject.AddComponent<KLEPEntityIdentity>();
            identity.Configure("entity.survivor.001", "team.human", 1f);
            identity.Died += HandleTargetDied;

            GameObject probe = new GameObject("Ground Probe");
            probe.transform.SetParent(targetObject.transform, false);
            probe.transform.localPosition = new Vector3(0f, -0.92f, 0f);

            targetRunner = targetObject.AddComponent<KLEPNeuronRunner>();
            targetRunner.Configure("neuron.survivor.001", false);
            targetCognitionSource = AttachNeutralCognition(
                targetObject,
                targetRunner,
                "survivor.001");

            targetGroundSensor = targetObject.AddComponent<KLEPGroundSensor>();
            targetGroundSensor.Configure(
                "sensor.survivor.ground",
                probe.transform,
                0.2f,
                1 << groundLayer,
                QueryTriggerInteraction.Ignore,
                groundKey);

            targetKeyboardSensor =
                targetObject.AddComponent<KLEPWasdInputSensor>();
            targetKeyboardSensor.Configure(
                "sensor.survivor.keyboard",
                wKey,
                aKey,
                sKey,
                dKey);

            targetMouseSensor =
                targetObject.AddComponent<KLEPMouseAimInputSensor>();
            targetMouseSensor.Configure(
                "sensor.survivor.mouse-aim",
                camera,
                targetObject.transform,
                mouseAimKey);

            targetController =
                targetObject.AddComponent<KLEPPlayerTargetController>();
            targetController.Configure(
                "provider.survivor.player",
                "sink.survivor.player",
                "action.survivor.locomotion",
                groundKey,
                wKey,
                aKey,
                sKey,
                dKey,
                mouseAimKey,
                targetObject.transform,
                0.08f,
                30f);

            targetObject.SetActive(true);
            return identity;
        }

        private static void CreateFacingMarker(Transform body)
        {
            GameObject facing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            facing.name = "Facing Marker";
            Destroy(facing.GetComponent<Collider>());
            facing.transform.SetParent(body, false);
            facing.transform.localPosition = new Vector3(0f, 0.25f, 0.65f);
            facing.transform.localScale = new Vector3(0.18f, 0.18f, 0.5f);
            SetColor(facing, Color.white);
        }

        private void CreateZombie(
            int entityLayer,
            int groundLayer,
            KLEPKeyAsset groundKey,
            KLEPKeyAsset enemyKey,
            KLEPKeyAsset moveTargetKey,
            KLEPKeyAsset attackTargetKey,
            KLEPKeyAsset edgeDangerKey,
            KLEPKeyAsset wanderDirectionKey)
        {
            GameObject zombie = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            zombie.name = "KLEP Zombie Agent";
            zombie.SetActive(false);
            zombie.layer = entityLayer;
            zombie.transform.position = new Vector3(0f, 1f, 0f);
            SetColor(zombie, new Color(0.15f, 0.7f, 0.22f));

            CreateFacingMarker(zombie.transform);

            var self = zombie.AddComponent<KLEPEntityIdentity>();
            self.Configure("entity.zombie.001", "team.zombie", 5f);

            GameObject probe = new GameObject("Ground Probe");
            probe.transform.SetParent(zombie.transform, false);
            probe.transform.localPosition = new Vector3(0f, -0.92f, 0f);

            zombieRunner = zombie.AddComponent<KLEPNeuronRunner>();
            zombieRunner.Configure("neuron.zombie.001", false);
            zombieCognitionSource = AttachNeutralCognition(
                zombie,
                zombieRunner,
                "zombie.001");

            zombieGroundSensor = zombie.AddComponent<KLEPGroundSensor>();
            zombieGroundSensor.Configure(
                "sensor.zombie.ground",
                probe.transform,
                0.2f,
                1 << groundLayer,
                QueryTriggerInteraction.Ignore,
                groundKey);

            zombieEdgeSensor = zombie.AddComponent<KLEPGroundEdgeSensor>();
            zombieEdgeSensor.Configure(
                "sensor.zombie.edge-ring",
                probe.transform,
                0.75f,
                0.35f,
                0.75f,
                1 << groundLayer,
                QueryTriggerInteraction.Ignore,
                edgeDangerKey);

            enemySensor = zombie.AddComponent<KLEPEnemySensor>();
            enemySensor.Configure(
                "sensor.zombie.enemy",
                self,
                zombie.transform,
                5f,
                1 << entityLayer,
                QueryTriggerInteraction.Ignore,
                32,
                enemyKey);

            zombieController = zombie.AddComponent<KLEPZombieController>();
            zombieController.Configure(
                "provider.zombie.test",
                "sink.zombie.test",
                "router.zombie.target",
                "router.zombie.wander",
                "goal.zombie.eat-human",
                "goal.zombie.wander",
                "goal.zombie.avoid-edge",
                "action.zombie.move",
                "action.zombie.attack",
                "action.zombie.wander",
                "action.zombie.avoid-edge",
                groundKey,
                enemyKey,
                moveTargetKey,
                attackTargetKey,
                edgeDangerKey,
                wanderDirectionKey,
                zombie.transform,
                enemySensor,
                zombieEdgeSensor,
                1.5f,
                0.04f,
                0.09f,
                1f,
                0x4B4C4550u,
                24);

            zombie.SetActive(true);
        }

        private static KLEPZombieCognitionSource AttachNeutralCognition(
            GameObject owner,
            KLEPNeuronRunner runner,
            string identitySuffix)
        {
            var probe = owner.AddComponent<KLEPObservatoryProbe>();
            probe.ConfigureRunner(runner);
            var source = owner.AddComponent<KLEPZombieCognitionSource>();
            source.Configure(
                "composition." + identitySuffix,
                "memory." + identitySuffix,
                "observer." + identitySuffix,
                "Valence",
                "Activation",
                probe);
            return source;
        }

        private static Camera CreateCameraAndLight()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                GameObject cameraObject = new GameObject("Zombie Test Camera");
                cameraObject.tag = "MainCamera";
                camera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
                camera.transform.position = new Vector3(3f, 8f, -10f);
                camera.transform.LookAt(new Vector3(3f, 0.75f, 0.5f));
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            }

            if (FindAnyObjectByType<Light>() == null)
            {
                GameObject lightObject = new GameObject("Zombie Test Light");
                Light light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.2f;
                lightObject.transform.rotation =
                    Quaternion.Euler(50f, -30f, 0f);
            }

            return camera;
        }

        private void HandleTargetDied(KLEPEntityIdentity deadTarget)
        {
            foreach (Collider collider in
                     deadTarget.GetComponentsInChildren<Collider>())
            {
                collider.enabled = false;
            }

            if (targetRenderer != null)
            {
                targetRenderer.material.color = Color.gray;
            }

            deadTarget.transform.localScale = new Vector3(1f, 0.25f, 1f);
            deadTarget.transform.position = new Vector3(
                deadTarget.transform.position.x,
                0.25f,
                deadTarget.transform.position.z);
        }

        private static void SetColor(GameObject targetObject, Color color)
        {
            Renderer renderer = targetObject.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = color;
            }
        }

        private void OnGUI()
        {
            const float width = 500f;
            GUILayout.BeginArea(
                new Rect(16f, 16f, width, 430f),
                GUI.skin.box);
            GUILayout.Label("KLEP Zombie: Sensor -> Key -> Lock -> Goal -> Child -> Effect");
            GUILayout.Label("Scores: Avoid Edge 100  >  Eat Human 50  >  Wander 10");

            if (zombieRunner == null ||
                !zombieRunner.IsInitialized ||
                zombieController.LastAppliedCycle < 0)
            {
                GUILayout.Label("Zombie Neuron is initializing...");
            }
            else
            {
                KLEPAgentTickTrace trace = zombieRunner.Agent.LastTrace;
                GUILayout.Label($"Tick: {trace.Decision.CycleIndex}");
                GUILayout.Label($"Ground: {zombieGroundSensor.LastObservation}");
                GUILayout.Label($"Enemies sampled: {enemySensor.LastDetectionCount}");
                GUILayout.Label($"Current Goal: {FriendlyId(zombieController.CurrentGoalId)}");
                GUILayout.Label($"Active child: {FriendlyId(zombieController.CurrentChildExecutableId)}");
                GUILayout.Label($"Unity effect: {zombieController.LastAction}");
                GUILayout.Label(
                    $"Edge ring support: {FormatProbeMask(zombieEdgeSensor.LastSupportedProbeMask)}  " +
                    $"missing={zombieEdgeSensor.LastObservation?.MissingCount ?? 0}");
                if (zombieEdgeSensor.LastObservation != null)
                {
                    GUILayout.Label(
                        $"Edge avoidance (local): " +
                        $"{zombieEdgeSensor.LastObservation.AvoidanceX:0.00}, " +
                        $"{zombieEdgeSensor.LastObservation.AvoidanceZ:0.00}");
                }
                GUILayout.Label($"Target: " +
                    $"{(string.IsNullOrEmpty(zombieController.LastTargetId) ? "none" : zombieController.LastTargetId)}");
                GUILayout.Label($"Sampled distance: " +
                    $"{zombieController.LastObservedDistance:0.00}");
                GUILayout.Label(
                    $"Move: {zombieController.MoveTickCount}  " +
                    $"Wander: {zombieController.WanderTickCount}  " +
                    $"Edge: {zombieController.EdgeAvoidTickCount}  " +
                    $"Attacks: {zombieController.AttackCount}");
                GUILayout.Label($"Target health: " +
                    $"{(target == null ? 0f : target.CurrentHealth):0.0}");
                GUILayout.Label($"Keys: {FormatKeys(trace.Decision.KeySnapshot)}");
                GUILayout.Label("Green = zombie, red = target, gray = defeated.");
            }
            GUILayout.Label($"Host rate: {DemoTargetFrameRate} frames/Ticks per second.  R = restart.");
            GUILayout.EndArea();

            GUILayout.BeginArea(
                new Rect(532f, 16f, width, 430f),
                GUI.skin.box);
            GUILayout.Label("KLEP Target: WASD + Mouse Aim");
            GUILayout.Label("Mouse faces. W/S move forward/back. A/D strafe.");
            GUILayout.Label("Start: watch Wander. Approach: trigger Eat Human. Lure it to a rim: trigger Avoid Edge.");

            if (targetRunner == null ||
                !targetRunner.IsInitialized ||
                targetController.LastAppliedCycle < 0)
            {
                GUILayout.Label("Target Neuron is initializing...");
                GUILayout.EndArea();
                return;
            }

            KLEPAgentTickTrace targetTrace = targetRunner.Agent.LastTrace;
            GUILayout.Label($"Tick: {targetTrace.Decision.CycleIndex}");
            GUILayout.Label($"Ground: {targetGroundSensor.LastObservation}");
            GUILayout.Label(
                $"Input: W={targetKeyboardSensor.LastObservation.W}  " +
                $"A={targetKeyboardSensor.LastObservation.A}  " +
                $"S={targetKeyboardSensor.LastObservation.S}  " +
                $"D={targetKeyboardSensor.LastObservation.D}");
            GUILayout.Label($"Mouse aim: " +
                $"{(targetMouseSensor.HasAim ? targetMouseSensor.LastAimWorldPoint.ToString("F2") : "none")}");
            GUILayout.Label($"Current Solo: " +
                $"{targetTrace.Decision.CurrentSoloExecutableId ?? "Patient"}");
            GUILayout.Label($"Unity effect: {targetController.LastAction}");
            GUILayout.Label($"Position: {target.transform.position:F2}");
            GUILayout.Label($"Move Ticks: {targetController.MovementTickCount}   " +
                $"Rotation Ticks: {targetController.RotationTickCount}");
            GUILayout.Label($"Keys: {FormatKeys(targetTrace.Decision.KeySnapshot)}");
            GUILayout.EndArea();
        }

        private static string FriendlyId(string stableId)
        {
            if (string.IsNullOrEmpty(stableId))
            {
                return "none";
            }

            const string GoalPrefix = "goal.zombie.";
            const string ActionPrefix = "action.zombie.";
            string value = stableId.StartsWith(GoalPrefix, StringComparison.Ordinal)
                ? stableId.Substring(GoalPrefix.Length)
                : stableId.StartsWith(ActionPrefix, StringComparison.Ordinal)
                    ? stableId.Substring(ActionPrefix.Length)
                    : stableId;
            return value.Replace('-', ' ');
        }

        private static string FormatProbeMask(int supportedMask)
        {
            return Convert.ToString(supportedMask & 0xFF, 2).PadLeft(8, '0');
        }

        private static string FormatKeys(KLEPKeySnapshot snapshot)
        {
            var keys = new StringBuilder();
            foreach (KLEPKeyFact fact in snapshot.Facts)
            {
                if (keys.Length > 0)
                {
                    keys.Append(", ");
                }

                keys.Append(fact.Definition.DisplayName);
            }

            return keys.Length == 0 ? "none" : keys.ToString();
        }
    }
}
