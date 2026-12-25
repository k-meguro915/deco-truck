// このファイルは、Unity の最後の正常なビルドから復元したもの（元のコメントは失われています）。
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
	public class TruckController : MonoBehaviour
	{
		public class MatSlot
		{
			public Renderer renderer;

			public int index;

			public string name;

			public Material original;
		}

		public const float Length = 10f;

		public const float Height = 3.6f;

		private const float WheelRadius = 0.5f;

		private const float SuspensionDistance = 0.25f;

		private const float EngineForce = 46000f;

		public const float MaxSpeed = 41.7f;

		private const float ReverseMaxSpeed = 5f;

		private const float BrakeTorquePerWheel = 7000f;

		private const float MaxSteerLow = 35f;

		private const float MaxSteerHigh = 2.6f;

		private const float ComHeight = 0.9f;

		private const float ComBaseZ = -0.3f;

		private static readonly string[] PartObjectNames = new string[4] { "Part_Aero", "Part_Chrome", "Part_Lights", "Part_Side" };

		public PlayerState State;

		public bool ControlEnabled;

		/// <summary>積んでいる荷物の状態（傷みの計算もここ）。</summary>
		public readonly CargoState Cargo = new CargoState();

		public float Clearance = 0.3f;

		public float LastDeliveryZoneTime = -100f;

		public bool MissedExit;

		/// <summary>MissedExit になった理由（JCT の間違いなど。空なら出口の通り過ぎ）。</summary>
		public string MissReason = "";

		public bool Autopilot;

		public Vector3[] AutoRoute;

		/// <summary>燃料の減り方の倍率（実在の高速道路の長距離便では、縮めた距離に合わせて少なくする）</summary>
		public static float FuelScale = 1f;

		// ステータス（ApplyLoadout で PlayerState.Stats から入る）
		public TruckStats Stats;

		private float topSpeed = 33.3f;

		/// <summary>駆動輪 1 本あたりのトルク（N·m）。後ろの 4 輪にかける。荷物を積むと加速がはっきり鈍るくらいに。</summary>
		private const float DriveTorque = 2900f;
		/// <summary>空気の抵抗（N / (m/s)²）。速いほど伸びなくなる。</summary>
		private const float AirDrag = 3.5f;
		/// <summary>タイヤが転がる抵抗（重さに対する割合）。</summary>
		private const float RollResistance = 0.008f;

		private float powerMul = 1f;

		private float handlingMul = 1f;

		private float fuelUseMul = 1f;

		private float tireGrip = 1f;

		private float weatherGrip = 1f;

		/// <summary>電飾がまわりを照らす光の強さの倍率（LightPart の設定。DecoLightShow が使う）。</summary>
		public float DecoGlowLight { get; private set; } = 1f;

		public float[] AutoSpeed;

		public int[] AutoStopIndex;

		public TrafficSignal[] AutoStopSignal;

		public int[] AutoStopAxis;

		private int autoIndex;

		private BoxCollider bodyCollider;

		private WheelCollider[] wheels = new WheelCollider[6];   // 4t は 4 輪（Build で作り直す）

		private Transform[] wheelVisuals = new Transform[6];

		private readonly GameObject[] partRoots = new GameObject[4];

		/// <summary>買って付けた部品の組（0 エアロ・1 メッキ・2 ライト電飾（行灯）・3 サイド）が今付いているか。</summary>
		public bool PartActive(int i)
		{
			return i >= 0 && i < partRoots.Length && partRoots[i] != null && partRoots[i].activeSelf;
		}

		private Transform visualRoot;

		private Light headL;

		private Light headR;

		private RoadBeam roadBeam;   // 夜に前の路面だけを照らす光

		private GameObject decoLights;

		public static readonly Vector3 CabEye = new Vector3(0.55f, 2.42f, 3.62f);

		private static readonly Vector3 WheelCenter = new Vector3(0.55f, 1.74f, 4.12f);

		private static readonly Vector3 WheelAxis = new Vector3(0f, 0.766f, -0.643f).normalized;

		private static readonly Vector3 SpeedCenter = new Vector3(0.74f, 1.77f, 4.372f);

		private static readonly Vector3 TachCenter = new Vector3(0.36f, 1.77f, 4.372f);

		private static readonly Vector3 FuelCenter = new Vector3(0.55f, 1.7f, 4.372f);

		private static readonly Vector3 ChandelierPoint = new Vector3(-0.05f, 3f, 4.25f);

		private Transform wheelPivot;

		private Transform speedPivot;

		private Transform tachPivot;

		private Transform fuelPivot;

		private Transform chandelierPivot;

		private float shownSteer;

		private float shownSpeed;

		private float shownRpm;

		private float shownFuel;

		private Vector3 chandelierAngle;

		private Vector3 chandelierVel;

		private Vector3 prevVelocity;

		private float steer;

		// 直進安定（DriveAssist）。ホイールベースは前輪（z 3.6）と後ろ2軸の真ん中（z -3.05）の間
		private HeadingHold headingHold = new HeadingHold(6.65f);

		private Vector3 lastVelocity;

		private bool hasLastVelocity;

		private static bool rivalPaint;

		public readonly List<MatSlot> Slots = new List<MatSlot>();

		public Rigidbody Body { get; private set; }

		public float ThrottleInput { get; private set; }

		/// <summary>ブレーキを踏んでいる強さ（0〜1）。走っている向きと逆にペダルを入れているとき（クリープの弱いブレーキは入れない）。</summary>
		public float BrakeInput { get; private set; }

		public float SpeedKmh => Velocity.magnitude * 3.6f;

		public float ForwardSpeed => Vector3.Dot(Velocity, base.transform.forward);

		/// <summary>速度。リプレイの再生中は記録の値（物理は止めている）。</summary>
		public Vector3 Velocity => ReplayDriven ? replayVelocity : Body.linearVelocity;

		/// <summary>リプレイの再生中（ReplayPlayer が位置を置き直している）。</summary>
		public bool ReplayDriven { get; private set; }

		/// <summary>見た目に使う損傷（煙）。リプレイの再生中は記録の値。</summary>
		public float ShownDamage => ReplayDriven ? replayDamage : (State != null ? State.damage : 0f);

		/// <summary>前輪の切れ角（度）。リプレイの再生中は記録の値。</summary>
		public float SteerAngle => ReplayDriven ? replaySteerAngle : wheels[0].steerAngle;

		public int WheelCount => wheelVisuals.Length;

		public Transform WheelVisual(int i) => wheelVisuals[i];

		private Vector3 replayVelocity;
		private float replayDamage, replaySteerAngle, replayRpm;

		/// <summary>リプレイの再生を始める：物理を止め、位置は ApplyReplay で置く。</summary>
		public void BeginReplay()
		{
			SetParked(true);
			Body.interpolation = RigidbodyInterpolation.None;   // 置いた位置を物理の補間で上書きしない
			ReplayDriven = true;
		}

		public void EndReplay()
		{
			ReplayDriven = false;
			replayVelocity = Vector3.zero;
			ThrottleInput = 0f;
			Body.interpolation = RigidbodyInterpolation.Interpolate;
		}

		public void ApplyReplay(Vector3 position, Quaternion rotation, Vector3 velocity, float rpm, float throttle, float steerAngle, float damage)
		{
			base.transform.SetPositionAndRotation(position, rotation);
			Body.position = position;
			Body.rotation = rotation;
			replayVelocity = velocity;
			replayRpm = rpm;
			ThrottleInput = throttle;
			replaySteerAngle = steerAngle;
			replayDamage = damage;
		}

		public bool InDeliveryZone => Time.time - LastDeliveryZoneTime < 0.25f;

		public float EngineRpm => shownRpm;

		public float SteerAmount => steer;

		public Transform VisualRoot => visualRoot;

		/// <summary>タイヤのグリップの倍率（雨の夜は滑りやすくする）。1 がふだん。付けているタイヤのパーツの倍率もかかる。</summary>
		public void SetGrip(float mul)
		{
			weatherGrip = mul;
			mul *= tireGrip;
			foreach (WheelCollider w in wheels)
			{
				if (w == null) continue;
				WheelFrictionCurve s = w.sidewaysFriction;
				s.stiffness = 1.25f * mul;
				w.sidewaysFriction = s;
				WheelFrictionCurve f = w.forwardFriction;
				f.stiffness = Mathf.Lerp(1f, mul, 0.7f);
				w.forwardFriction = f;
			}
		}

		public Light DomeLight { get; private set; }

		public Transform ChandelierPivot => chandelierPivot;

		public GameObject DecoLights => decoLights;

		private TruckTypePart truckType;

		/// <summary>組み立てたときの車種（null は標準の大型）。</summary>
		public TruckTypePart TruckType => truckType;

		/// <summary>標準の大型より荷台が何 m 長いか（マイナスは短い）。</summary>
		public float ExtendM => truckType != null ? truckType.extendM : 0f;

		/// <summary>標準の大型の z を、この車の z に写す（荷台に付く部品を車種に合わせるとき）。</summary>
		public float MapZ(float z) => Is4t ? MapPoint(new Vector3(0f, 2f, z)).z : TruckTypePart.Map(z, ExtendM);

		/// <summary>4t の車体か（寸法・車輪の数・運転席の位置が大型と違う）。</summary>
		public bool Is4t => truckType != null && truckType.truckClass == TruckTypePart.TruckClass.Medium4t;

		/// <summary>標準の大型での位置を、この車の位置に写す（後付けの飾り・灯り・煙など）。</summary>
		public Vector3 MapPoint(Vector3 p) => Is4t ? TruckTypePart.MapPoint4t(p) : new Vector3(p.x, p.y, TruckTypePart.Map(p.z, ExtendM));

		/// <summary>運転手の目の位置（車種ごと）。</summary>
		public Vector3 EyePoint => Is4t ? CabEye4t : CabEye;

		/// <summary>車庫・ショップで横や後ろから見るときに、カメラをずらす量（大型より長い分）。</summary>
		public float ShowroomExtend => Is4t ? -1.6f : ExtendM;

		private static readonly Vector3 CabEye4t = new Vector3(0.5f, 1.8f, 2.68f);

		/// <summary>重心の前後の位置（荷物なし）。</summary>
		private float CenterZ => Is4t ? 0.75f : -0.3f - ExtendM * 0.4f;

		/// <summary>この車が、その車種（null は標準）で組んであるか。</summary>
		public bool IsType(TruckTypePart type)
		{
			string a = truckType != null && !string.IsNullOrEmpty(truckType.modelName) ? truckType.modelName : "DekotoraTruck";
			string b = type != null && !string.IsNullOrEmpty(type.modelName) ? type.modelName : "DekotoraTruck";
			return a == b && Mathf.Approximately(ExtendM, type != null ? type.extendM : 0f);
		}

		private string ModelName => truckType != null && !string.IsNullOrEmpty(truckType.modelName) ? truckType.modelName : "DekotoraTruck";

		public event Action<string> Incident;

		public static TruckController Create(Transform parent)
		{
			return Create(parent, null);
		}

		/// <summary>車種（null は標準の大型）を決めて組み立てる。車種はあとから替えられない（替えるときは作り直す）。</summary>
		public static TruckController Create(Transform parent, TruckTypePart type)
		{
			GameObject obj = new GameObject("Dekotora");
			obj.transform.SetParent(parent, worldPositionStays: false);
			TruckController truckController = obj.AddComponent<TruckController>();
			if (type != null && type.truckClass != TruckTypePart.TruckClass.Large && Resources.Load<GameObject>(type.modelName) == null)
			{
				Debug.LogWarning("[TruckController] 車種のモデル Resources/" + type.modelName + " がありません。標準の大型で組みます（Tools/make_truck4t.py で作れます）。");
				type = null;
			}
			truckController.truckType = type;
			truckController.Build();
			DriveAssistDebugKeys.AttachTo(obj);   // F9・F10 で操作アシストを確かめる（エディタ・開発用ビルドだけ）
			return truckController;
		}

		private void Build()
		{
			Body = base.gameObject.AddComponent<Rigidbody>();
			Body.mass = 8000f;
			Body.linearDamping = 0.005f;
			Body.angularDamping = 0.3f;
			Body.interpolation = RigidbodyInterpolation.Interpolate;
			Body.isKinematic = true;
			bodyCollider = base.gameObject.AddComponent<BoxCollider>();
			SetBodyWidth(2.5f);
			float wheelR = 0.5f;
			float[,] array = new float[6, 2]
			{
				{ -1.05f, 3.6f },
				{ 1.05f, 3.6f },
				{ -1.05f, MapZ(-2.4f) },
				{ 1.05f, MapZ(-2.4f) },
				{ -1.05f, MapZ(-3.7f) },
				{ 1.05f, MapZ(-3.7f) }
			};
			if (Is4t)
			{
				// 4t：後ろは1軸（ダブルタイヤ）。make_truck4t.py の車軸の位置・タイヤの大きさに合わせる
				wheelR = 0.415f;
				array = new float[4, 2] { { -0.915f, 3.02f }, { 0.915f, 3.02f }, { -0.84f, -1.72f }, { 0.84f, -1.72f } };
				wheels = new WheelCollider[4];
				wheelVisuals = new Transform[4];
				headingHold = new HeadingHold(4.74f);
			}
			Material mat = Prim.Mat(new Color(0.05f, 0.05f, 0.05f), 0f, 0f, 0.2f);
			Material mat2 = Prim.Mat(new Color(0.75f, 0.75f, 0.78f), 0f, 0.9f, 0.8f);
			for (int i = 0; i < wheels.Length; i++)
			{
				GameObject obj = new GameObject("WheelCollider_" + i);
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.localPosition = new Vector3(array[i, 0], wheelR + 0.075f, array[i, 1]);
				WheelCollider wheelCollider = obj.AddComponent<WheelCollider>();
				wheelCollider.radius = wheelR;
				wheelCollider.suspensionDistance = 0.25f;
				wheelCollider.mass = 100f;
				wheelCollider.forceAppPointDistance = 0.4f;
				wheelCollider.wheelDampingRate = 1f;
				WheelFrictionCurve sidewaysFriction = wheelCollider.sidewaysFriction;
				sidewaysFriction.stiffness = 1.25f;
				wheelCollider.sidewaysFriction = sidewaysFriction;
				wheelCollider.ConfigureVehicleSubsteps(5f, 12, 15);
				wheels[i] = wheelCollider;
				GameObject gameObject = new GameObject("WheelVisual_" + i);
				gameObject.transform.SetParent(base.transform, worldPositionStays: false);
				gameObject.transform.localPosition = new Vector3(array[i, 0], wheelR, array[i, 1]);
				float num = ((i < 2) ? 0.38f : 0.6f);
				Prim.Cylinder("Tire", gameObject.transform, Vector3.zero, wheelR * 2f, num, mat).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
				float num2 = ((array[i, 0] < 0f) ? (-1f) : 1f);
				Prim.Cylinder("Hub", gameObject.transform, new Vector3(num2 * num * 0.5f, 0f, 0f), 0.55f, 0.04f, mat2).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
				wheelVisuals[i] = gameObject.transform;
			}
			BuildVisual();
			BuildHeadlights();
			ApplySuspension();
			Body.centerOfMass = new Vector3(0f, Is4t ? 0.8f : 0.9f, CenterZ);
			base.gameObject.AddComponent<TruckRideFx>();   // 接地影・タイヤの回転のぼかし
		}

		private void BuildVisual()
		{
			visualRoot = new GameObject("Visual").transform;
			visualRoot.SetParent(base.transform, worldPositionStays: false);
			Material mat = Prim.Mat(new Color(0.06f, 0.06f, 0.07f), 0f, 0.2f);
			Material mat2 = Prim.Mat(new Color(0.55f, 0.04f, 0.05f), 0f, 0.4f, 0.75f);
			Material mat3 = Prim.Mat(new Color(0.7f, 0.72f, 0.75f), 0f, 0.6f, 0.6f);
			Material mat4 = Prim.Mat(new Color(0.05f, 0.07f, 0.1f), 0f, 0.3f, 0.9f);
			Material mat5 = Prim.Mat(new Color(0.9f, 0.9f, 0.93f), 0f, 1f, 0.92f);
			Material mat6 = Prim.Mat(new Color(1f, 0.95f, 0.8f), 3f);
			Material mat7 = Prim.Mat(new Color(1f, 0.08f, 0.04f), 2.5f);
			Material mat8 = Prim.Mat(new Color(1f, 0.6f, 0.1f), 4f);
			Material mat9 = Prim.Mat(new Color(1f, 0.1f, 0.08f), 4f);
			Material mat10 = Prim.Mat(new Color(0.75f, 0.1f, 0.1f), 0f, 0.8f, 0.85f);
			Material mat11 = Prim.Mat(new Color(0.1f, 0.2f, 0.5f), 0.15f, 0.2f, 0.6f);
			Transform transform = new GameObject("BodyPrimitive").transform;
			transform.SetParent(visualRoot, worldPositionStays: false);
			Prim.Box("Chassis", transform, new Vector3(0f, 0.8f, -0.3f), new Vector3(2.2f, 0.35f, 9.4f), mat);
			Prim.Box("Cab", transform, new Vector3(0f, 1.95f, 4.1f), new Vector3(2.45f, 2.5f, 1.8f), mat2);
			Prim.Box("Windshield", transform, new Vector3(0f, 2.5f, 5.01f), new Vector3(2.1f, 0.9f, 0.05f), mat4);
			Prim.Box("Cargo", transform, new Vector3(0f, 2.35f, -1f), new Vector3(2.5f, 2.5f, 8f), mat3);
			Prim.Box("Bumper", transform, new Vector3(0f, 0.75f, 5.05f), new Vector3(2.4f, 0.3f, 0.2f), mat);
			Prim.Box("HeadL", transform, new Vector3(-0.85f, 1.05f, 5.02f), new Vector3(0.4f, 0.2f, 0.06f), mat6);
			Prim.Box("HeadR", transform, new Vector3(0.85f, 1.05f, 5.02f), new Vector3(0.4f, 0.2f, 0.06f), mat6);
			Prim.Box("TailL", transform, new Vector3(-0.9f, 1f, -5.02f), new Vector3(0.45f, 0.2f, 0.06f), mat7);
			Prim.Box("TailR", transform, new Vector3(0.9f, 1f, -5.02f), new Vector3(0.45f, 0.2f, 0.06f), mat7);
			Transform transform2 = new GameObject(PartObjectNames[0]).transform;
			transform2.SetParent(visualRoot, worldPositionStays: false);
			Prim.Box("FrontSpoiler", transform2, new Vector3(0f, 0.42f, 5.25f), new Vector3(2.5f, 0.45f, 0.55f), mat2);
			Prim.Box("SpoilerLip", transform2, new Vector3(0f, 0.22f, 5.5f), new Vector3(2.5f, 0.06f, 0.25f), mat5);
			Prim.Box("RoofVisor", transform2, new Vector3(0f, 3.35f, 4.7f), new Vector3(2.5f, 0.3f, 1.3f), mat2);
			Prim.Box("RearSpoiler", transform2, new Vector3(0f, 0.5f, -5.15f), new Vector3(2.5f, 0.4f, 0.35f), mat2);
			Transform transform3 = new GameObject(PartObjectNames[1]).transform;
			transform3.SetParent(visualRoot, worldPositionStays: false);
			Prim.Box("ChromeBumper", transform3, new Vector3(0f, 0.8f, 5.14f), new Vector3(2.46f, 0.42f, 0.12f), mat5);
			Prim.Box("ChromeRearBumper", transform3, new Vector3(0f, 0.8f, -5.08f), new Vector3(2.46f, 0.36f, 0.12f), mat5);
			Prim.Box("TankL", transform3, new Vector3(-1f, 0.85f, 1.4f), new Vector3(0.5f, 0.5f, 1.6f), mat5);
			Prim.Box("TankR", transform3, new Vector3(1f, 0.85f, 1.4f), new Vector3(0.5f, 0.5f, 1.6f), mat5);
			Prim.Box("MirrorL", transform3, new Vector3(-1.42f, 2.6f, 4.75f), new Vector3(0.12f, 0.55f, 0.25f), mat5);
			Prim.Box("MirrorR", transform3, new Vector3(1.42f, 2.6f, 4.75f), new Vector3(0.12f, 0.55f, 0.25f), mat5);
			Prim.Box("Grille", transform3, new Vector3(0f, 1.55f, 5.02f), new Vector3(1.6f, 0.7f, 0.06f), mat5);
			Prim.Box("CargoTrimTop", transform3, new Vector3(0f, 3.62f, -1f), new Vector3(2.54f, 0.06f, 8.04f), mat5);
			Prim.Box("CargoTrimBottom", transform3, new Vector3(0f, 1.1f, -1f), new Vector3(2.54f, 0.08f, 8.04f), mat5);
			Transform transform4 = new GameObject(PartObjectNames[2]).transform;
			transform4.SetParent(visualRoot, worldPositionStays: false);
			Prim.Box("Andon", transform4, new Vector3(0f, 3.42f, 5f), new Vector3(1.6f, 0.4f, 0.2f), mat9);
			Prim.Box("MuralL", transform4, new Vector3(-1.26f, 2.35f, -1f), new Vector3(0.03f, 1.9f, 7.2f), mat11);
			Prim.Box("MuralR", transform4, new Vector3(1.26f, 2.35f, -1f), new Vector3(0.03f, 1.9f, 7.2f), mat11);
			for (float num = -4.8f; num <= 2.81f; num += 0.5f)
			{
				Prim.Sphere("Bulb", transform4, new Vector3(-1.27f, 3.52f, num), 0.13f, mat8);
				Prim.Sphere("Bulb", transform4, new Vector3(1.27f, 3.52f, num), 0.13f, mat8);
				Prim.Sphere("Bulb", transform4, new Vector3(-1.27f, 1.18f, num), 0.13f, mat8);
				Prim.Sphere("Bulb", transform4, new Vector3(1.27f, 1.18f, num), 0.13f, mat8);
			}
			for (float num2 = -1.1f; num2 <= 1.11f; num2 += 0.275f)
			{
				Prim.Sphere("Bulb", transform4, new Vector3(num2, 3.22f, 5.02f), 0.13f, mat8);
				Prim.Sphere("Bulb", transform4, new Vector3(num2, 0.62f, 5.16f), 0.11f, mat8);
				Prim.Sphere("Bulb", transform4, new Vector3(num2, 3.52f, -5.02f), 0.13f, mat9);
				Prim.Sphere("Bulb", transform4, new Vector3(num2, 1.25f, -5.02f), 0.13f, mat9);
			}
			Transform transform5 = new GameObject(PartObjectNames[3]).transform;
			transform5.SetParent(visualRoot, worldPositionStays: false);
			Prim.Box("SkirtL", transform5, new Vector3(-1.35f, 0.72f, -0.6f), new Vector3(0.2f, 0.6f, 6.6f), mat10);
			Prim.Box("SkirtR", transform5, new Vector3(1.35f, 0.72f, -0.6f), new Vector3(0.2f, 0.6f, 6.6f), mat10);
			Prim.Box("SkirtTrimL", transform5, new Vector3(-1.44f, 0.98f, -0.6f), new Vector3(0.03f, 0.06f, 6.6f), mat5);
			Prim.Box("SkirtTrimR", transform5, new Vector3(1.44f, 0.98f, -0.6f), new Vector3(0.03f, 0.06f, 6.6f), mat5);
			partRoots[0] = transform2.gameObject;
			partRoots[1] = transform3.gameObject;
			partRoots[2] = transform4.gameObject;
			partRoots[3] = transform5.gameObject;
			GameObject gameObject = Resources.Load<GameObject>(ModelName);
			if (gameObject == null && ModelName != "DekotoraTruck")
			{
				Debug.LogWarning("[TruckController] 車種のモデル Resources/" + ModelName + " がありません。標準の大型で組みます（Tools/make_dekotora_types.py で作れます）。");
				gameObject = Resources.Load<GameObject>("DekotoraTruck");
			}
			if (gameObject != null)
			{
				GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, visualRoot, worldPositionStays: false);
				gameObject2.name = "Model";
				Collider[] componentsInChildren = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
				foreach (Collider obj in componentsInChildren)
				{
					obj.enabled = false;
					UnityEngine.Object.Destroy(obj);
				}
				newCabin = SwapInterior(gameObject2);
				ApplyModelMaterials(gameObject2, Slots);
				SetupCabin(gameObject2);
				transform.gameObject.SetActive(value: false);
				Transform[] componentsInChildren2 = gameObject2.GetComponentsInChildren<Transform>(includeInactive: true);
				Transform[] array;
				for (int j = 0; j < PartObjectNames.Length; j++)
				{
					array = componentsInChildren2;
					foreach (Transform transform6 in array)
					{
						if (transform6.name == PartObjectNames[j])
						{
							partRoots[j].SetActive(value: false);
							partRoots[j] = transform6.gameObject;
							break;
						}
					}
				}
				Transform transform7 = null;
				Transform transform8 = null;
				array = componentsInChildren2;
				foreach (Transform transform9 in array)
				{
					if (transform9.name == "Proto_WheelFront")
					{
						transform7 = transform9;
					}
					else if (transform9.name == "Proto_WheelRear")
					{
						transform8 = transform9;
					}
				}
				for (int k = 0; k < wheelVisuals.Length; k++)
				{
					Transform transform10 = ((k < 2) ? transform7 : transform8);
					if (transform10 == null)
					{
						continue;
					}
					foreach (Transform item in wheelVisuals[k])
					{
						item.gameObject.SetActive(value: false);
					}
					GameObject obj2 = UnityEngine.Object.Instantiate(transform10.gameObject, wheelVisuals[k], worldPositionStays: false);
					obj2.name = "WheelModel";
					bool flag = k % 2 == 0;
					float num3 = ((k < 2 || Is4t) ? 0f : 0.12f);   // 4t の原型はダブルタイヤの真ん中が原点
					obj2.transform.localPosition = new Vector3(flag ? num3 : (0f - num3), 0f, 0f);
					// 大きさと向きは、モデルの根元の分も含める（形が cm で書き出されたモデルは、根元に 100 倍が付いている）
					Vector3 protoScale = transform10.lossyScale;
					Vector3 rootScale = visualRoot.lossyScale;
					obj2.transform.localRotation = (flag ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity) * (Quaternion.Inverse(visualRoot.rotation) * transform10.rotation);
					obj2.transform.localScale = new Vector3(protoScale.x / rootScale.x, protoScale.y / rootScale.y, protoScale.z / rootScale.z);
					obj2.SetActive(value: true);
				}
				array = componentsInChildren2;
				foreach (Transform transform11 in array)
				{
					if (transform11.name.StartsWith("Wheel") || transform11.name.StartsWith("Proto_"))
					{
						transform11.gameObject.SetActive(value: false);
					}
				}
			}
			decoLights = new GameObject("DecoLights");
			decoLights.transform.SetParent(base.transform, worldPositionStays: false);
			AddGlow(decoLights.transform, new Vector3(-2.2f, 1.6f, -1f), new Color(1f, 0.6f, 0.2f), 9f, 14f);
			AddGlow(decoLights.transform, new Vector3(2.2f, 1.6f, -1f), new Color(1f, 0.6f, 0.2f), 9f, 14f);
			AddGlow(decoLights.transform, new Vector3(0f, 0.5f, -1f), new Color(0.5f, 0.3f, 1f), 6f, 12f);
			AddGlow(decoLights.transform, new Vector3(0f, 2f, MapZ(-6.2f)), new Color(1f, 0.15f, 0.1f), 7f, 10f);
			decoLights.SetActive(value: false);
			// 電飾の光の色を、路面にも落とす（点光源の色・強さを毎フレーム読む）
			GroundGlow.Attach(this, decoLights);
			for (int l = 0; l < partRoots.Length; l++)
			{
				partRoots[l].SetActive(value: false);
			}
		}

		private static Light AddGlow(Transform parent, Vector3 localPos, Color color, float range, float intensity)
		{
			GameObject obj = new GameObject("Glow");
			obj.transform.SetParent(parent, worldPositionStays: false);
			obj.transform.localPosition = localPos;
			Light obj2 = obj.AddComponent<Light>();
			obj2.type = LightType.Point;
			obj2.range = range;
			obj2.intensity = intensity;
			obj2.color = color;
			obj2.shadows = LightShadows.None;
			return obj2;
		}

		/// <summary>
		/// オープニングで主人公が乗る、飾りのない仕事のトラック（運転席から見る用）。
		/// 本編と同じモデルを使い、内装の金華山・シャンデリア・電飾などを地味な色に替えるか隠す。
		/// 当たり判定・車輪・追加パーツは付けない。ミラーは SideMirrors を別に付ける。
		/// </summary>
		public static GameObject CreatePlainCabModel(Transform parent)
		{
			GameObject prefab = Resources.Load<GameObject>("DekotoraTruck");
			if (prefab == null)
			{
				return null;
			}
			GameObject model = UnityEngine.Object.Instantiate(prefab, parent, worldPositionStays: false);
			model.name = "PlainCabModel";
			foreach (Collider c in model.GetComponentsInChildren<Collider>(includeInactive: true))
			{
				c.enabled = false;
				UnityEngine.Object.Destroy(c);
			}
			// 元の材質の名前を覚えてから、本編の材質を付ける
			Renderer[] renderers = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			string[][] names = new string[renderers.Length][];
			for (int i = 0; i < renderers.Length; i++)
			{
				Material[] m = renderers[i].sharedMaterials;
				names[i] = new string[m.Length];
				for (int k = 0; k < m.Length; k++) names[i][k] = m[k] != null ? m[k].name : "";
			}
			ApplyModelMaterials(model);

			Material white = Prim.MatPaint(new Color(0.86f, 0.87f, 0.88f), 0.2f, 0.55f, 0.9f);
			Material aluminum = Prim.Mat(new Color(0.66f, 0.68f, 0.71f), 0f, 0.75f, 0.48f);
			Material cloth = Prim.Mat(new Color(0.2f, 0.2f, 0.21f), 0f, 0f, 0.12f);
			Material plastic = Prim.Mat(new Color(0.07f, 0.07f, 0.075f), 0f, 0.05f, 0.35f);
			Material bulbOff = Prim.Mat(new Color(0.35f, 0.33f, 0.3f), 0f, 0.2f, 0.7f);
			for (int i = 0; i < renderers.Length; i++)
			{
				Material[] m = renderers[i].sharedMaterials;
				for (int k = 0; k < m.Length && k < names[i].Length; k++)
				{
					string n = names[i][k];
					Material x = null;
					if (n.StartsWith("DT_CabPaint")) x = white;
					else if (n.StartsWith("DT_Mural") || n.StartsWith("DT_Andon")) x = aluminum;
					else if (n.StartsWith("DT_Kinkazan") || n.StartsWith("DT_Velvet") || n.StartsWith("DT_Leopard") || n.StartsWith("DT_Sakura")
						|| n.StartsWith("DT_Botan") || n.StartsWith("DT_Suede") || n.StartsWith("DT_FloorMat")) x = cloth;
					else if (n.StartsWith("DT_Gold") || n.StartsWith("DT_Crystal") || n.StartsWith("DT_Knob") || n.StartsWith("DT_Petal")
						|| n.StartsWith("DT_Flower") || n.StartsWith("DT_Gel") || n.StartsWith("DT_Frame") || n.StartsWith("DT_Plush")
						|| n.StartsWith("DT_Wood") || n.StartsWith("DT_Marble") || n.StartsWith("DT_Leather") || n.StartsWith("DT_Nav")) x = plastic;
					else if (n.StartsWith("DT_Bulb")) x = bulbOff;
					if (x != null) m[k] = x;
				}
				renderers[i].sharedMaterials = m;
			}
			string[] hide = { "Chandelier", "InteriorDeco", "InteriorTuft" };
			foreach (Transform t in model.GetComponentsInChildren<Transform>(includeInactive: true))
			{
				if (Array.IndexOf(hide, t.name) >= 0 || t.name.StartsWith("Part_") || t.name.StartsWith("Proto_"))
				{
					t.gameObject.SetActive(value: false);
				}
				Renderer r = t.GetComponent<Renderer>();
				if (r != null)
				{
					r.gameObject.layer = 0;
					if (t.name == "CabGlass") r.shadowCastingMode = ShadowCastingMode.Off;
				}
			}
			return model;
		}

		/// <param name="capture">渡すと、材質の部分（元の材質の名前つき）を記録する。電飾を後から差し替えるときに使う</param>
		public static GameObject CreateRivalModel(Transform parent, List<MatSlot> capture = null)
		{
			GameObject gameObject = Resources.Load<GameObject>("DekotoraTruck");
			if (gameObject == null)
			{
				return null;
			}
			GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, parent, worldPositionStays: false);
			gameObject2.name = "RivalModel";
			Collider[] componentsInChildren = gameObject2.GetComponentsInChildren<Collider>(includeInactive: true);
			foreach (Collider obj in componentsInChildren)
			{
				obj.enabled = false;
				UnityEngine.Object.Destroy(obj);
			}
			rivalPaint = true;
			try
			{
				ApplyModelMaterials(gameObject2, capture);
			}
			finally
			{
				rivalPaint = false;
			}
			string[] array = new string[14]
			{
				"Interior", "InteriorProps", "DashBody", "Seats", "CabDetails", "SteeringWheel", "Chandelier", "NeedleSpeed", "NeedleTach", "NeedleFuel",
				"ShiftKnob", "InteriorTuft", "InteriorDeco", "InteriorSeats"
			};
			Transform[] componentsInChildren2 = gameObject2.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren2)
			{
				if (Array.IndexOf(array, transform.name) >= 0 || transform.name.StartsWith("Proto_"))
				{
					transform.gameObject.SetActive(value: false);
				}
				if (transform.name.StartsWith("Part_"))
				{
					transform.gameObject.SetActive(value: true);
				}
				Renderer component = transform.GetComponent<Renderer>();
				if (component != null)
				{
					component.gameObject.layer = 0;
				}
			}
			return gameObject2;
		}

		/// <summary>
		/// 名前が prefix で始まる材料の部分（サブメッシュ）を形から取り除く。
		/// その部分を囲む箱の中に収まる、ほかの材料の三角形（額縁など）も一緒に取り除く。
		/// </summary>
		private static void RemoveSubmeshes(GameObject model, string prefix)
		{
			foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(includeInactive: true))
			{
				MeshFilter mf = mr.GetComponent<MeshFilter>();
				if (mf == null || mf.sharedMesh == null) continue;
				Material[] mats = mr.sharedMaterials;
				Mesh src = mf.sharedMesh;
				List<int> targets = new List<int>();
				for (int i = 0; i < mats.Length && i < src.subMeshCount; i++)
					if (mats[i] != null && mats[i].name.StartsWith(prefix)) targets.Add(i);
				if (targets.Count == 0) continue;
				Mesh mesh = UnityEngine.Object.Instantiate(src);
				mesh.name = src.name;
				Vector3[] v = mesh.vertices;
				Bounds box = new Bounds();
				bool first = true;
				foreach (int i in targets)
					foreach (int k in mesh.GetTriangles(i))
					{
						if (first) { box = new Bounds(v[k], Vector3.zero); first = false; }
						else box.Encapsulate(v[k]);
					}
				box.Expand(0.15f);
				string[] fabrics = { "DT_Leopard", "DT_Botan", "DT_Kinkazan", "DT_Suede", "DT_Sakura", "DT_FloorMat" };
				for (int i = 0; i < mesh.subMeshCount; i++)
				{
					if (targets.Contains(i)) { mesh.SetTriangles(new int[0], i); continue; }
					// ダッシュの布（台の面）は残す
					string mn = i < mats.Length && mats[i] != null ? mats[i].name : "";
					bool fabric = false;
					foreach (string f in fabrics) if (mn.StartsWith(f)) fabric = true;
					if (fabric) continue;
					int[] tri = mesh.GetTriangles(i);
					List<int> keep = new List<int>(tri.Length);
					for (int t = 0; t + 2 < tri.Length; t += 3)
					{
						Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
						bool small = (a - b).sqrMagnitude < 0.5f && (b - c).sqrMagnitude < 0.5f && (c - a).sqrMagnitude < 0.5f;
						if (small && box.Contains(a) && box.Contains(b) && box.Contains(c)) continue;
						keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
					}
					if (keep.Count != tri.Length) mesh.SetTriangles(keep, i);
				}
				mf.sharedMesh = mesh;
			}
		}

		static readonly Dictionary<string, Material> surfCache = new Dictionary<string, Material>();

		/// <summary>外装用の材質：細かい凹凸（法線）と、うっすらした汚れ。tile = 1m あたりの繰り返し数（形の UV は 1 = 1m）。</summary>
		private static Material Surf(Color c, float metallic, float smoothness, InteriorSurfaces.Kind kind, float bump, float tile, float grime)
		{
			string key = c.ToString("F3") + metallic + smoothness + kind + bump + tile + grime;
			Material m;
			if (surfCache.TryGetValue(key, out m) && m != null) return m;
			m = new Material(Prim.Mat(c, 0f, metallic, smoothness));
			InteriorSurfaces.Apply(m, kind, bump);
			m.mainTextureScale = new Vector2(tile, tile);
			// ヘアラインの金属・ゴムは実写素材（Resources/TruckTex）があればそれを使う
			TruckTextures.ApplyPhoto(m, kind, 1f);
			if (grime > 0f) InteriorSurfaces.ApplyGrime(m, 0.3f / Mathf.Max(0.01f, 1f) );
			if (grime > 0f && m.HasProperty("_DetailAlbedoMapScale")) m.SetFloat("_DetailAlbedoMapScale", grime);
			surfCache[key] = m;
			return m;
		}

		private static void ApplyModelMaterials(GameObject model, List<MatSlot> capture = null)
		{
			// ほとんど重なっている面の間を空ける（ちらつき防止）
			TruckLayerGap.Apply(model);
			// 外装の UV が無い面に、箱型の投影で UV を付ける（質感のテクスチャが 1 色にならないように）
			TruckSurfaceUV.EnsureBoxUVs(model);
			Texture2D texture2D = Resources.Load<Texture2D>("DekotoraMural");
			Texture2D texture2D2 = Resources.Load<Texture2D>("DekotoraMuralRear");
			Texture2D texture2D3 = Resources.Load<Texture2D>(rivalPaint ? "RivalAndon" : "DekotoraAndon");
			if (rivalPaint)
			{
				Texture2D texture2D4 = Resources.Load<Texture2D>("RivalMural");
				if (texture2D4 != null)
				{
					texture2D = texture2D4;
					texture2D2 = texture2D4;
				}
			}
			Texture2D tex = Resources.Load<Texture2D>("Kinkazan");
			Texture2D tex2 = Resources.Load<Texture2D>("GaugeSpeed");
			Texture2D tex3 = Resources.Load<Texture2D>("GaugeTach");
			Texture2D tex4 = Resources.Load<Texture2D>("GaugeFuel");
			Texture2D tex5 = Resources.Load<Texture2D>("Leopard");
			Texture2D tex6 = Resources.Load<Texture2D>("Sakura");
			Texture2D tex7 = Resources.Load<Texture2D>("Botan");
			Texture2D tex8 = Resources.Load<Texture2D>("FloorMat");
			Texture2D tex9 = Resources.Load<Texture2D>("Suede");
			Texture2D texture2D5 = Resources.Load<Texture2D>("NavScreen");
			Texture2D texture2D6 = Resources.Load<Texture2D>("FrameOoiri");
			Texture2D velvetTex = Resources.Load<Texture2D>("Velvet");
			Texture2D woodTex = Resources.Load<Texture2D>("Wood");
			Texture2D marbleTex = Resources.Load<Texture2D>("Marble");
			// ダッシュの上の「大入」の額は台にめり込んで見えるので外す
			RemoveSubmeshes(model, "DT_Frame");
			Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				Material[] sharedMaterials = renderer.sharedMaterials;
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					string text = ((sharedMaterials[j] != null) ? sharedMaterials[j].name : "");
					Material material = null;
					if (text.StartsWith("DT_MuralRear"))
					{
						material = ((texture2D2 != null) ? Prim.MatTex(texture2D2, Color.white, 0.8f, 0f, 0.5f) : Prim.Mat(new Color(0.1f, 0.2f, 0.5f), 0.3f));
					}
					else if (text.StartsWith("DT_Mural"))
					{
						material = ((texture2D != null) ? Prim.MatTex(texture2D, Color.white, 0.8f, 0f, 0.5f) : Prim.Mat(new Color(0.1f, 0.2f, 0.5f), 0.3f));
					}
					else if (text.StartsWith("DT_Andon"))
					{
						material = ((texture2D3 != null) ? Prim.MatTex(texture2D3, Color.white, 2.2f, 0f, 0.4f) : Prim.Mat(new Color(1f, 0.1f, 0.08f), 4f));
					}
					else if (text.StartsWith("DT_Chassis"))
					{
						material = Surf(new Color(0.035f, 0.035f, 0.04f), 0.15f, 0.42f, InteriorSurfaces.Kind.Plastic, 0.3f, 3f, 0.5f);
					}
					else if (text.StartsWith("DT_CabPaint"))
					{
						material = TruckTextures.Scratched(rivalPaint ? Prim.MatPaint(new Color(0.03f, 0.1f, 0.42f), 0.5f, 0.65f, 0.97f) : Prim.MatPaint(new Color(0.5f, 0.02f, 0.04f), 0.35f, 0.62f, 0.97f));
					}
					else if (text.StartsWith("DT_Cargo"))
					{
						// 荷台のアルミの箱：低い朝日・夕日で屋根全体が白く飛ばないよう、つやは控えめ（実物も細かい傷と汚れで鈍く光る）
						material = Surf(new Color(0.44f, 0.46f, 0.49f), 0.55f, 0.38f, InteriorSurfaces.Kind.Brushed, 0.18f, 2f, 0.65f);
					}
					else if (text.StartsWith("DT_Aluminum"))
					{
						material = Surf(new Color(0.64f, 0.66f, 0.7f), 0.7f, 0.55f, InteriorSurfaces.Kind.Brushed, 0.25f, 4f, 0.45f);
					}
					else if (text.StartsWith("DT_GlassCab"))
					{
						material = Prim.MatGlass(new Color(0.03f, 0.06f, 0.09f, 0.3f));
					}
					else if (text.StartsWith("DT_Glass"))
					{
						material = Prim.Mat(new Color(0.02f, 0.04f, 0.07f), 0f, 0.4f, 0.96f);
					}
					else if (text.StartsWith("DT_Kinkazan"))
					{
						material = Fabric(tex, new Color(0.6f, 0.05f, 0.1f), 0.55f, InteriorSurfaces.Kind.Kinkazan, 1f, 0.25f);
					}
					else if (text.StartsWith("DT_Gold"))
					{
						material = Prim.Mat(new Color(1f, 0.76f, 0.3f), 0.25f, 1f, 0.8f);
					}
					else if (text.StartsWith("DT_Velvet"))
					{
						// 赤いベルベット（シートの土手・床・コンソール）
						material = Fabric(velvetTex, new Color(0.55f, 0.03f, 0.05f), 0.3f, InteriorSurfaces.Kind.Velour, 0.7f, 0f);
					}
					else if (text.StartsWith("DT_Wood"))
					{
						// 木のハンドル（つやのある塗装）
						material = woodTex != null ? Prim.MatTex(woodTex, Color.white, 0.04f, 0f, 0.9f) : Prim.Mat(new Color(0.3f, 0.13f, 0.06f), 0f, 0f, 0.9f);
					}
					else if (text.StartsWith("DT_Marble"))
					{
						// コンソールの大理石
						material = marbleTex != null ? Prim.MatTex(marbleTex, Color.white, 0.04f, 0f, 0.95f) : Prim.Mat(new Color(0.25f, 0.16f, 0.11f), 0f, 0f, 0.95f);
					}
					else if (text.StartsWith("DT_CrystalGold"))
					{
						material = Prim.Mat(new Color(1f, 0.8f, 0.45f), 0.8f, 0f, 0.98f);
					}
					else if (text.StartsWith("DT_BulbWarm"))
					{
						material = Prim.Mat(new Color(1f, 0.85f, 0.6f), 6f);
					}
					else if (text.StartsWith("DT_Dash"))
					{
						material = Bumped(Prim.Mat(new Color(0.05f, 0.05f, 0.055f), 0f, 0.05f, 0.38f), InteriorSurfaces.Kind.Plastic, 0.35f);
					}
					else if (text.StartsWith("DT_Rubber"))
					{
						material = Surf(new Color(0.035f, 0.035f, 0.035f), 0f, 0.25f, InteriorSurfaces.Kind.Rubber, 0.4f, 8f, 0f);
					}
					else if (text.StartsWith("DT_Leather"))
					{
						material = Bumped(Prim.Mat(new Color(0.32f, 0.02f, 0.03f), 0f, 0.05f, 0.5f), InteriorSurfaces.Kind.Leather, 0.6f);
					}
					else if (text.StartsWith("DT_Mirror"))
					{
						material = Prim.Mat(new Color(0.7f, 0.72f, 0.75f), 0f, 1f, 0.86f);
					}
					else if (text.StartsWith("DT_DomeLens"))
					{
						material = Prim.Mat(new Color(1f, 0.88f, 0.7f), 2.2f, 0f, 0.6f);
					}
					else if (text.StartsWith("DT_Yellow"))
					{
						material = Prim.Mat(new Color(0.95f, 0.72f, 0.08f), 0f, 0f, 0.6f);
					}
					else if (text.StartsWith("DT_Red"))
					{
						material = Prim.Mat(new Color(0.8f, 0.05f, 0.05f), 0.3f, 0.1f, 0.5f);
					}
					else if (text.StartsWith("DT_GaugeSpeed"))
					{
						material = GaugeMat(tex2);
					}
					else if (text.StartsWith("DT_GaugeTach"))
					{
						material = GaugeMat(tex3);
					}
					else if (text.StartsWith("DT_GaugeFuel"))
					{
						material = GaugeMat(tex4);
					}
					else if (text.StartsWith("DT_Needle"))
					{
						material = Prim.Mat(new Color(1f, 0.15f, 0.05f), 4f);
					}
					else if (text.StartsWith("DT_Display"))
					{
						material = Prim.Mat(new Color(0.2f, 1f, 0.5f), 3f);
					}
					else if (text.StartsWith("DT_LampGreen"))
					{
						material = Prim.Mat(new Color(0.2f, 1f, 0.3f), 3f);
					}
					else if (text.StartsWith("DT_LampAmber"))
					{
						material = Prim.Mat(new Color(1f, 0.6f, 0.1f), 3f);
					}
					else if (text.StartsWith("DT_LampRed"))
					{
						material = Prim.Mat(new Color(1f, 0.1f, 0.05f), 3f);
					}
					else if (text.StartsWith("DT_LampBlue"))
					{
						material = Prim.Mat(new Color(0.2f, 0.5f, 1f), 3f);
					}
					else if (text.StartsWith("DT_KnobCrystal"))
					{
						material = GlowGlass(new Color(0.86f, 0.93f, 1f, 0.55f), new Color(0.14f, 0.18f, 0.25f));
					}
					else if (text.StartsWith("DT_KnobCore"))
					{
						material = GlowGlass(new Color(0.75f, 0.88f, 1f, 0.18f), new Color(0.08f, 0.12f, 0.18f));
					}
					else if (text.StartsWith("DT_KnobBubble"))
					{
						material = Prim.Mat(new Color(0.72f, 0.8f, 0.88f), 0.12f, 0f, 0.98f);
					}
					else if (text.StartsWith("DT_CrystalPink"))
					{
						material = Prim.Mat(new Color(1f, 0.25f, 0.75f), 0.9f, 0f, 0.98f);
					}
					else if (text.StartsWith("DT_Crystal"))
					{
						material = Prim.Mat(new Color(0.85f, 0.9f, 1f), 0.5f, 0f, 0.98f);
					}
					else if (text.StartsWith("DT_Leopard"))
					{
						material = Fabric(tex5, new Color(0.8f, 0.55f, 0.25f), 0.22f, InteriorSurfaces.Kind.Velour, 0.6f, 0f);
					}
					else if (text.StartsWith("DT_Sakura"))
					{
						material = Fabric(tex6, new Color(0.95f, 0.65f, 0.75f), 0.3f, InteriorSurfaces.Kind.Crepe, 0.8f, 0f);
					}
					else if (text.StartsWith("DT_Botan"))
					{
						material = Fabric(tex7, new Color(0.3f, 0.08f, 0.4f), 0.5f, InteriorSurfaces.Kind.Brocade, 0.7f, 0.1f);
					}
					else if (text.StartsWith("DT_FloorMat"))
					{
						material = Fabric(tex8, new Color(0.15f, 0.1f, 0.08f), 0.08f, InteriorSurfaces.Kind.Carpet, 1f, 0f);
					}
					else if (text.StartsWith("DT_Suede"))
					{
						material = Fabric(tex9, new Color(0.6f, 0.6f, 0.58f), 0.12f, InteriorSurfaces.Kind.Suede, 0.6f, 0f);
					}
					else if (text.StartsWith("DT_NavMenu"))
					{
						Texture2D menuTex = Resources.Load<Texture2D>("NavMenu");
						material = menuTex != null ? Prim.MatTex(menuTex, Color.white, 1.2f, 0f, 0.9f) : Prim.Mat(new Color(0.1f, 0.2f, 0.4f), 1f);
					}
					else if (text.StartsWith("DT_Nav"))
					{
						material = ((texture2D5 != null) ? Prim.MatTex(texture2D5, Color.white, 1.3f, 0f, 0.9f) : Prim.Mat(new Color(0.1f, 0.2f, 0.4f), 1f));
					}
					else if (text.StartsWith("DT_Frame"))
					{
						material = ((texture2D6 != null) ? Prim.MatTex(texture2D6, Color.white, 0.3f, 0f, 0.6f) : Prim.Mat(new Color(0.8f, 0.1f, 0.1f), 0.2f));
					}
					else if (text.StartsWith("DT_PetalLight"))
					{
						material = Prim.Mat(new Color(1f, 0.72f, 0.84f), 0.3f, 0f, 0.35f);
					}
					else if (text.StartsWith("DT_Petal"))
					{
						material = Prim.Mat(new Color(1f, 0.5f, 0.72f), 0.3f, 0f, 0.35f);
					}
					else if (text.StartsWith("DT_Plush"))
					{
						material = Prim.Mat(new Color(0.04f, 0.04f, 0.05f), 0f, 0f, 0.05f);
					}
					else if (text.StartsWith("DT_White"))
					{
						material = Prim.Mat(new Color(0.95f, 0.95f, 0.92f), 0.1f, 0f, 0.5f);
					}
					else if (text.StartsWith("DT_Gel"))
					{
						material = Prim.Mat(new Color(0.2f, 0.5f, 1f), 1f, 0f, 0.9f);
					}
					else if (text.StartsWith("DT_Flower"))
					{
						material = Prim.Mat(new Color(1f, 0.3f, 0.7f), 2.5f);
					}
					else if (text.StartsWith("DT_Chrome"))
					{
						material = TruckTextures.Chrome(Prim.Mat(new Color(0.92f, 0.93f, 0.96f), 0f, 0.85f, 0.9f));
					}
					else if (text.StartsWith("DT_HeadLight"))
					{
						material = Prim.Mat(new Color(1f, 0.95f, 0.8f), 5f);
					}
					else if (text.StartsWith("DT_TailLight"))
					{
						material = Prim.Mat(new Color(1f, 0.06f, 0.03f), 3.5f);
					}
					else if (text.StartsWith("DT_BulbAmber"))
					{
						material = Prim.Mat(new Color(1f, 0.55f, 0.08f), 7f);
					}
					else if (text.StartsWith("DT_BulbRed"))
					{
						material = Prim.Mat(new Color(1f, 0.08f, 0.06f), 7f);
					}
					else if (text.StartsWith("DT_BulbBlue"))
					{
						material = Prim.Mat(new Color(0.2f, 0.45f, 1f), 7f);
					}
					else if (text.StartsWith("DT_Neon"))
					{
						material = Prim.Mat(new Color(0.45f, 0.25f, 1f), 6f);
					}
					else if (text.StartsWith("DT_SidePaint"))
					{
						material = (rivalPaint ? Prim.Mat(new Color(0.06f, 0.18f, 0.6f), 0f, 0.8f, 0.9f) : Prim.Mat(new Color(0.6f, 0.05f, 0.07f), 0f, 0.8f, 0.88f));
					}
					else if (text.StartsWith("DT_Tire"))
					{
						material = Surf(new Color(0.07f, 0.07f, 0.074f), 0f, 0.4f, InteriorSurfaces.Kind.Rubber, 0.6f, 8f, 1f);
					}
					if (material != null)
					{
						sharedMaterials[j] = material;
					}
					capture?.Add(new MatSlot
					{
						renderer = renderer,
						index = j,
						name = text,
						original = sharedMaterials[j]
					});
				}
				renderer.sharedMaterials = sharedMaterials;
			}
		}

		public static Material GlowGlass(Color color, Color glow)
		{
			Material material = Prim.MatGlass(color, 0.99f);
			if (material.HasProperty("_EmissionColor"))
			{
				material.EnableKeyword("_EMISSION");
				material.SetColor("_EmissionColor", glow);
			}
			return material;
		}

		public static Material Fabric(Texture2D tex, Color fallback, float smoothness, InteriorSurfaces.Kind kind, float bump, float metallic)
		{
			Material obj = ((tex == null) ? new Material(Prim.Mat(fallback, 0.04f, metallic, smoothness)) : Prim.MatTex(tex, Color.white, 0.045f, metallic, smoothness));
			InteriorSurfaces.Apply(obj, kind, bump);
			return obj;
		}

		public static Material Bumped(Material shared, InteriorSurfaces.Kind kind, float bump)
		{
			Material material = new Material(shared);
			InteriorSurfaces.Apply(material, kind, bump);
			return material;
		}

		private static Material GaugeMat(Texture2D tex)
		{
			if (tex == null)
			{
				return Prim.Mat(new Color(0.05f, 0.05f, 0.06f), 0.2f);
			}
			return Prim.MatTex(tex, Color.white, 1.1f, 0f, 0.85f);
		}

		private bool newCabin;   // 新しい内装（CabInterior.fbx）に入れ替えたか

		private static readonly string[] OldInterior =
		{
			"Interior", "InteriorProps", "DashBody", "Seats", "CabDetails", "SteeringWheel", "Chandelier", "NeedleSpeed", "NeedleTach", "NeedleFuel",
			"ShiftKnob", "InteriorTuft", "InteriorDeco", "InteriorSeats"
		};

		/// <summary>
		/// 本体のモデルに入っている古い内装を外して、別に作った内装（Resources/CabInterior・CabInterior_4t、Tools/make_interior.py）を付ける。
		/// 部品と材質の名前は同じなので、ガレージの着せ替えはそのまま効く。無ければ古い内装のまま。
		/// </summary>
		private bool SwapInterior(GameObject model)
		{
			GameObject prefab = Resources.Load<GameObject>(Is4t ? "CabInterior_4t" : "CabInterior");
			if (prefab == null) return false;
			foreach (Transform t in model.GetComponentsInChildren<Transform>(includeInactive: true))
			{
				if (t == null || t == model.transform || Array.IndexOf(OldInterior, t.name) < 0) continue;
				t.gameObject.SetActive(value: false);
				t.SetParent(null, worldPositionStays: false);   // 消えるのはフレームの終わりなので、先に外しておく
				UnityEngine.Object.Destroy(t.gameObject);
			}
			GameObject cab = UnityEngine.Object.Instantiate(prefab, model.transform.parent, worldPositionStays: false);
			cab.name = "InteriorModel";   // Interior で始まる名前は、ChaseCamera が車内の部品として扱う
			cab.transform.SetParent(model.transform, worldPositionStays: true);
			return true;
		}

		private void SetupCabin(GameObject model)
		{
			Transform part = null;
			Transform part2 = null;
			Transform part3 = null;
			Transform part4 = null;
			Transform part5 = null;
			Transform[] componentsInChildren = model.GetComponentsInChildren<Transform>(includeInactive: true);
			foreach (Transform transform in componentsInChildren)
			{
				if (transform.name == "SteeringWheel")
				{
					part = transform;
				}
				else if (transform.name == "NeedleSpeed")
				{
					part2 = transform;
				}
				else if (transform.name == "NeedleTach")
				{
					part3 = transform;
				}
				else if (transform.name == "NeedleFuel")
				{
					part4 = transform;
				}
				else if (transform.name == "Chandelier")
				{
					part5 = transform;
				}
				else if (transform.name == "CabGlass")
				{
					Renderer component = transform.GetComponent<Renderer>();
					if (component != null)
					{
						component.shadowCastingMode = ShadowCastingMode.Off;
					}
				}
			}
			bool m4 = Is4t;   // 4t の数字は make_truck4t.py の build_interior と同じ
			wheelPivot = MakePivot("SteeringPivot", m4 ? (newCabin ? new Vector3(0.5f, 1.298f, 3.189f) : new Vector3(0.5f, 1.395f, 3.3f)) : WheelCenter, part);
			speedPivot = MakePivot("SpeedNeedlePivot", m4 ? (newCabin ? new Vector3(0.652f, 1.322f, 3.3906f) : new Vector3(0.63f, 1.455f, 3.522f)) : SpeedCenter, part2);
			tachPivot = MakePivot("TachNeedlePivot", m4 ? (newCabin ? new Vector3(0.348f, 1.322f, 3.3906f) : new Vector3(0.37f, 1.455f, 3.522f)) : TachCenter, part3);
			fuelPivot = MakePivot("FuelNeedlePivot", m4 ? (newCabin ? new Vector3(0.5f, 1.266f, 3.3906f) : new Vector3(0.5f, 1.372f, 3.518f)) : FuelCenter, part4);
			chandelierPivot = MakePivot("ChandelierPivot", m4 ? (newCabin ? new Vector3(-0.1f, 2.408f, 3.1f) : new Vector3(-0.1f, 2.352f, 3.16f)) : ChandelierPoint, part5);
			Light light2 = (DomeLight = AddGlow(base.transform, m4 ? new Vector3(0f, 2.3f, 2.95f) : new Vector3(0f, 2.93f, 3.95f), new Color(1f, 0.8f, 0.64f), 3.2f, m4 && newCabin ? 1.2f : 2f));
			light2.shadows = LightShadows.Soft;
			light2.shadowStrength = 0.85f;
			light2.shadowNearPlane = 0.05f;
			light2.shadowBias = 0.02f;
			light2.shadowNormalBias = 0.2f;
			try
			{
				Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData, Unity.RenderPipelines.Universal.Runtime");
				if (type != null)
				{
					Component component2 = light2.GetComponent(type);
					if (component2 == null)
					{
						component2 = light2.gameObject.AddComponent(type);
					}
					PropertyInfo property = type.GetProperty("additionalLightsShadowResolutionTier");
					if (property != null)
					{
						property.SetValue(component2, 0, null);
					}
				}
			}
			catch (Exception)
			{
			}
			AddGlow(base.transform, m4 ? (newCabin ? new Vector3(-0.2f, 2.05f, 3.2f) : new Vector3(-0.25f, 1.85f, 3.45f)) : new Vector3(-0.3f, 2.4f, 4.5f), new Color(1f, 0.85f, 0.75f), 1.6f, m4 && newCabin ? 0.25f : 0.7f);
			AddGlow(base.transform, m4 ? new Vector3(0.1f, 1.15f, 3.35f) : new Vector3(0.1f, 1.35f, 4.1f), new Color(0.7f, 0.3f, 1f), 1.6f, 0.8f);
			AddGlow(base.transform, m4 ? (newCabin ? new Vector3(0.22f, 1.85f, 2.9f) : new Vector3(0.15f, 1.6f, 3.1f)) : new Vector3(0.2f, 2.05f, 3.82f), new Color(0.85f, 0.92f, 1f), 0.7f, m4 && newCabin ? 0.2f : 0.6f);
		}

		private Transform MakePivot(string name, Vector3 localCenter, Transform part)
		{
			if (part == null)
			{
				return null;
			}
			GameObject gameObject = new GameObject(name);
			gameObject.transform.SetParent(visualRoot, worldPositionStays: false);
			gameObject.transform.localPosition = localCenter;
			gameObject.transform.localRotation = Quaternion.identity;
			part.SetParent(gameObject.transform, worldPositionStays: true);
			return gameObject.transform;
		}

		private void UpdateCabin(float dt)
		{
			if (dt <= 0f)
			{
				return;
			}
			float b = SteerAngle * 12f;
			shownSteer = Mathf.Lerp(shownSteer, b, 1f - Mathf.Exp(-14f * dt));
			if (wheelPivot != null)
			{
				wheelPivot.localRotation = Quaternion.AngleAxis(shownSteer, WheelAxis);
			}
			float num = ((Body.isKinematic && !ReplayDriven) ? 0f : SpeedKmh);
			shownSpeed = Mathf.Lerp(shownSpeed, num, 1f - Mathf.Exp(-8f * dt));
			if (speedPivot != null)
			{
				speedPivot.localRotation = Quaternion.AngleAxis(-135f + 270f * Mathf.Clamp01(shownSpeed / 160f), Vector3.back);
			}
			float b2 = 650f;
			if (ControlEnabled)
			{
				float[] array = new float[8] { 14f, 28f, 44f, 62f, 84f, 108f, 135f, 165f };
				float num2 = 0f;
				for (int i = 0; i < array.Length; i++)
				{
					if (num < array[i] || i == array.Length - 1)
					{
						float num3 = Mathf.Clamp01((num - num2) / (array[i] - num2));
						b2 = 900f + num3 * 1600f + ThrottleInput * 300f;
						break;
					}
					num2 = array[i];
				}
				if (num < 2f)
				{
					b2 = 650f + ThrottleInput * 900f;
				}
			}
			shownRpm = ReplayDriven ? replayRpm : Mathf.Lerp(shownRpm, b2, 1f - Mathf.Exp(-6f * dt));
			if (tachPivot != null)
			{
				tachPivot.localRotation = Quaternion.AngleAxis(-135f + 270f * Mathf.Clamp01(shownRpm / 3500f), Vector3.back);
			}
			float b3 = ((State != null) ? Mathf.Clamp01(State.fuel / State.TankLiters) : 0.5f);
			shownFuel = Mathf.Lerp(shownFuel, b3, 1f - Mathf.Exp(-2f * dt));
			if (fuelPivot != null)
			{
				fuelPivot.localRotation = Quaternion.AngleAxis(-135f + 270f * shownFuel, Vector3.back);
			}
			if (chandelierPivot != null)
			{
				Vector3 vector = (ReplayDriven ? replayVelocity : (Body.isKinematic ? Vector3.zero : Body.linearVelocity));
				Vector3 vector2 = base.transform.InverseTransformDirection((vector - prevVelocity) / dt);
				prevVelocity = vector;
				vector2 = Vector3.ClampMagnitude(vector2, 12f);
				Vector3 vector3 = new Vector3(Mathf.Clamp(vector2.z * 3.5f, -30f, 30f), 0f, Mathf.Clamp((0f - vector2.x) * 3.5f, -30f, 30f));
				chandelierVel += (vector3 - chandelierAngle) * (35f * dt) - chandelierVel * (2.5f * dt);
				chandelierAngle += chandelierVel * dt;
				chandelierPivot.localRotation = Quaternion.Euler(chandelierAngle.x, 0f, chandelierAngle.z);
			}
		}

		private void BuildHeadlights()
		{
			headL = MakeHeadlight("HeadlightL", -0.85f);
			headR = MakeHeadlight("HeadlightR", 0.85f);
			roadBeam = RoadBeam.Attach(base.transform, Is4t ? 4.2f : 5.2f);
		}

		private Light MakeHeadlight(string name, float x)
		{
			GameObject obj = new GameObject(name);
			obj.transform.SetParent(base.transform, worldPositionStays: false);
			obj.transform.localPosition = Is4t ? new Vector3(x, 1.165f, 4.12f) : new Vector3(x, 1.1f, 5.15f);
			obj.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
			Light obj2 = obj.AddComponent<Light>();
			obj2.type = LightType.Spot;
			obj2.spotAngle = 55f;
			obj2.innerSpotAngle = 30f;
			obj2.range = 80f;
			obj2.intensity = 22f;
			obj2.color = new Color(1f, 0.95f, 0.85f);
			obj2.shadows = LightShadows.None;
			return obj2;
		}

		public void ApplyLoadout(PlayerState state, JobDef job, LoadBalance balance, bool strapped)
		{
			State = state;
			ShowBodyParts(false);
			float num = job?.cargoKg ?? 0f;
			Stats = state.Stats(num);
			Body.mass = Stats.massKg;
			topSpeed = Stats.topSpeedKmh / 3.6f;
			powerMul = Stats.powerMul;
			handlingMul = Stats.handlingMul;
			fuelUseMul = Stats.fuelUseMul;
			state.fuel = Mathf.Min(state.fuel, Stats.tankLiters);
			SetBodyWidth(state.Width);
			Clearance = state.Clearance;
			float num2 = 0f;
			if (job != null)
			{
				float num3 = num / Body.mass;
				switch (balance)
				{
				case LoadBalance.Front:
					num2 = 3f * num3;
					break;
				case LoadBalance.Rear:
					num2 = -3f * num3;
					break;
				}
			}
			Body.centerOfMass = new Vector3(0f, Is4t ? 0.8f : 0.9f, CenterZ + (Is4t ? num2 * 0.7f : num2));
			ApplySuspension();
			Cargo.Load(job, strapped);
			LightPart lightPart = state.Equipped<LightPart>(PartCategory.DecoLights);
			bool flag = state.IsEquipped(PartCategory.DecoLights);
			float range = (lightPart != null ? lightPart.headlightRange : (flag ? 110f : 80f));
			float intensity = (lightPart != null ? lightPart.headlightIntensity : (flag ? 90f : 60f));
			DecoGlowLight = (lightPart != null ? lightPart.glowLight : 1f);
			TirePart tirePart = state.Equipped<TirePart>(PartCategory.Tires);
			tireGrip = (tirePart != null ? tirePart.grip : 1f);
			SetGrip(weatherGrip);
			headL.range = range;
			headR.range = range;
			// 近い車の後ろが白く飛ばないよう、パーツの明るさは控えめに効かせる
			headL.intensity = intensity * 0.35f;
			headR.intensity = intensity * 0.35f;
			roadBeam.Set(intensity, range);
			if (decoLights != null)
			{
				decoLights.SetActive(flag);
			}
		}

		public void PreviewAllParts(bool on)
		{
			if (State != null)
			{
				ShowBodyParts(on);
				if (decoLights != null)
				{
					decoLights.SetActive(on || State.IsEquipped(PartCategory.DecoLights));
				}
			}
		}

		/// <summary>車体モデルに付いている部品（エアロ・メッキ・電飾・サイド）を、付けているパーツに合わせて出し入れする。</summary>
		private void ShowBodyParts(bool all)
		{
			foreach (PartCategory c in PartCategories.All)
			{
				int i = PartCategories.BodyPartIndex(c);
				if (i >= 0 && i < partRoots.Length && partRoots[i] != null)
				{
					partRoots[i].SetActive(all || (State != null && State.IsEquipped(c)));
					CustomPart equippedPart = State != null ? State.Equipped(c) : null;
					UpdateShapeKit(i, equippedPart);
					TintBodyPart(i, equippedPart);
				}
			}
		}

		private readonly GameObject[] shapeRoots = new GameObject[4];

		private readonly BodyShape[] shapeBuilt = new BodyShape[4];

		/// <summary>
		/// 付けているパーツの形違い（CustomPart.shape）を、モデルの部品に足して組む。形が変わったときだけ作り直す。
		/// 作った物は材質の枠（Slots）に入れるので、ガレージの色替え（TruckStyler）や部品の色（tintBody）にも従う。
		/// </summary>
		private void UpdateShapeKit(int i, CustomPart p)
		{
			BodyShape want = p != null ? p.shape : BodyShape.Standard;
			if (want != shapeBuilt[i] || (want != BodyShape.Standard && shapeRoots[i] == null))
			{
				if (shapeRoots[i] != null)
				{
					Transform old = shapeRoots[i].transform;
					Slots.RemoveAll((MatSlot sl) => sl.renderer == null || sl.renderer.transform.IsChildOf(old));
					UnityEngine.Object.Destroy(shapeRoots[i]);
					shapeRoots[i] = null;
				}
				shapeBuilt[i] = want;
				if (want != BodyShape.Standard)
				{
					GameObject root = new GameObject("ShapeKit_" + PartObjectNames[i] + "_" + want);
					root.transform.SetParent(visualRoot, worldPositionStays: false);
					int layer = base.gameObject.layer;
					BodyShapeKit.Build(want, root.transform, SlotMaterial, MapZ, Is4t ? (Func<Vector3, Vector3>)TruckTypePart.MapPoint4t : null, delegate(Renderer r, string slot)
					{
						r.gameObject.layer = layer;
						Slots.Add(new MatSlot { renderer = r, index = 0, name = slot, original = r.sharedMaterial });
					});
					shapeRoots[i] = root;
				}
			}
			if (shapeRoots[i] != null)
			{
				shapeRoots[i].SetActive(partRoots[i] != null && partRoots[i].activeSelf);
			}
		}

		private readonly Dictionary<string, Material> slotFallback = new Dictionary<string, Material>();

		/// <summary>車体で今その材質の枠に入っている材質（無ければ代わりの材質）。</summary>
		private Material SlotMaterial(string slotName)
		{
			foreach (MatSlot sl in Slots)
			{
				if (sl.renderer == null || !sl.name.StartsWith(slotName))
				{
					continue;
				}
				Material[] mats = sl.renderer.sharedMaterials;
				if (sl.index < mats.Length && mats[sl.index] != null)
				{
					return mats[sl.index];
				}
			}
			Material m;
			if (!slotFallback.TryGetValue(slotName, out m))
			{
				switch (slotName)
				{
				case BodyShapeKit.Chrome: m = Prim.Mat(new Color(0.92f, 0.93f, 0.96f), 0f, 0.85f, 0.9f); break;
				case BodyShapeKit.Paint: m = Prim.Mat(new Color(0.55f, 0.04f, 0.05f), 0f, 0.4f, 0.75f); break;
				case BodyShapeKit.Red: m = Prim.Mat(new Color(1f, 0.1f, 0.08f), 4f); break;
				case BodyShapeKit.Blue: m = Prim.Mat(new Color(0.2f, 0.4f, 1f), 4f); break;
				case BodyShapeKit.Neon: m = Prim.Mat(new Color(0.6f, 0.3f, 1f), 6f); break;
				case BodyShapeKit.Andon: m = Prim.Mat(new Color(1f, 0.95f, 0.8f), 2f); break;
				default: m = Prim.Mat(new Color(1f, 0.6f, 0.1f), 4f); break;
				}
				slotFallback[slotName] = m;
			}
			return m;
		}

		private MaterialPropertyBlock tintBlock;

		private MaterialPropertyBlock emptyBlock;

		/// <summary>
		/// 車体の部品（エアロ・メッキ・サイド）を、付けているパーツの色（CustomPart.tintBody）に染める。
		/// 材質はそのままで、色だけを上書きする（電飾・行灯・荷台の絵・ガラスは染めない）。電飾の部品（番号 2）は染めない。
		/// </summary>
		private void TintBodyPart(int i, CustomPart p)
		{
			if (i == 2 || partRoots[i] == null)
			{
				return;
			}
			if (tintBlock == null)
			{
				tintBlock = new MaterialPropertyBlock();
				emptyBlock = new MaterialPropertyBlock();
			}
			bool on = p != null && p.tintBody;
			if (on)
			{
				tintBlock.Clear();
				tintBlock.SetColor("_BaseColor", p.bodyTint);
				tintBlock.SetColor("_Color", p.bodyTint);
			}
			Transform root = partRoots[i].transform;
			Transform kit = shapeRoots[i] != null ? shapeRoots[i].transform : null;
			foreach (MatSlot sl in Slots)
			{
				if (sl.renderer == null || !(sl.renderer.transform.IsChildOf(root) || (kit != null && sl.renderer.transform.IsChildOf(kit))) || !Tintable(sl.name))
				{
					continue;
				}
				sl.renderer.SetPropertyBlock(on ? tintBlock : emptyBlock, sl.index);
			}
		}

		private static bool Tintable(string slotName)
		{
			if (string.IsNullOrEmpty(slotName))
			{
				return false;
			}
			string[] skip = { "Bulb", "Neon", "Andon", "Mural", "Glass", "Lens", "Lamp", "Light", "Rubber", "Tire" };
			foreach (string k in skip)
			{
				if (slotName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return false;
				}
			}
			return true;
		}

		private void SetBodyWidth(float width)
		{
			if (Is4t)
			{
				bodyCollider.center = new Vector3(0f, 1.85f, 0.1f);
				bodyCollider.size = new Vector3(width, 2.7f, 8.2f);
				return;
			}
			bodyCollider.center = new Vector3(0f, 2.0249999f, -ExtendM * 0.5f);
			bodyCollider.size = new Vector3(width, 3.1499999f, 10f + ExtendM);
		}

		private void ApplySuspension()
		{
			float num = Body.mass * 9.81f / (float)wheels.Length / 0.05f;
			float damper = 1f * Mathf.Sqrt(num * Body.mass / (float)wheels.Length);
			for (int i = 0; i < wheels.Length; i++)
			{
				JointSpring suspensionSpring = wheels[i].suspensionSpring;
				suspensionSpring.spring = num;
				suspensionSpring.damper = damper;
				suspensionSpring.targetPosition = 0.5f;
				wheels[i].suspensionSpring = suspensionSpring;
			}
		}

		public static float EstimateAcceleration(float massKg, float power = 1f)
		{
			return 46000f * power / massKg;
		}

		public void Place(Vector3 position, Quaternion rotation)
		{
			if (!Body.isKinematic)
			{
				Body.linearVelocity = Vector3.zero;
				Body.angularVelocity = Vector3.zero;
			}
			base.transform.SetPositionAndRotation(position, rotation);
			Body.position = position;
			Body.rotation = rotation;
			Physics.SyncTransforms();
			steer = 0f;
			headingHold.Reset();
			hasLastVelocity = false;
			joltGraceUntil = Time.time + 2f;
			MissedExit = false;
			MissReason = "";
			Autopilot = false;
			autoIndex = 0;
		}

		public void SetParked(bool parked)
		{
			ControlEnabled = !parked;
			Body.isKinematic = parked;
			hasLastVelocity = false;
			joltGraceUntil = Time.time + 2f;
			if (!parked)
			{
				Body.WakeUp();
			}
		}

		private void FixedUpdate()
		{
			if (Body.isKinematic)
			{
				return;
			}
			float fixedDeltaTime = Time.fixedDeltaTime;
			float steerIn = (ControlEnabled ? GameInput.Horizontal : 0f);
			float pedal = (ControlEnabled ? GameInput.Vertical : 0f);
			bool flag = !ControlEnabled || GameInput.Handbrake;
			bool auto = ControlEnabled && Autopilot && AutoRoute != null && AutoRoute.Length > 2;
			if (auto)
			{
				AutoDrive(out steerIn, out pedal);
				flag = false;
			}
			float t = 0f;
			float num = 1f;
			bool flag2 = true;
			if (State != null)
			{
				t = Mathf.InverseLerp(50f, 100f, State.fatigue);
				if (State.damage >= 60f)
				{
					num = 0.65f;
				}
				flag2 = State.fuel > 0f;
			}
			float num2 = Mathf.Lerp(4f, 1.4f, t) * handlingMul;
			float forwardSpeed = ForwardSpeed;
			// 速度でハンドルを鈍く（DriveAssist）：速いときは切り込む速さをゆっくりに（自動運転はそのまま）
			float steerRate = auto ? num2 : DriveAssist.SteerRate(num2, steer, steerIn, forwardSpeed);
			steer = Mathf.MoveTowards(steer, steerIn, steerRate * fixedDeltaTime);
			// ハンドリング性能：速いときの切れ角が変わる（止まっているときの最大の切れ角は同じ）
			float num3 = Mathf.Lerp(35f, 2.6f * handlingMul, Mathf.Pow(Mathf.InverseLerp(0f, 41.7f, Mathf.Abs(forwardSpeed)), 0.45f));
			// 直進安定（DriveAssist）：ハンドルを戻している間、ふらつきを止めて向きを保つ切れ角を足す
			bool holdUsable = ControlEnabled && !auto && !flag && pedal > -0.05f && wheels[0].isGrounded && wheels[1].isGrounded;
			float holdAngle = headingHold.Step(base.transform, Body, steerIn, forwardSpeed, num3, holdUsable, fixedDeltaTime);
			float steerAngle = Mathf.Clamp(steer * num3 + holdAngle, 0f - num3, num3);
			wheels[0].steerAngle = steerAngle;
			wheels[1].steerAngle = steerAngle;
			float num4 = 0f;
			float num5 = 0f;
			ThrottleInput = 0f;
			BrakeInput = 0f;
			if (pedal > 0.05f)
			{
				if (forwardSpeed > -0.5f)
				{
					ThrottleInput = pedal;
					float num6 = Mathf.Clamp01(forwardSpeed / topSpeed);
					float num7 = num6 * num6;
					num4 = pedal * (1f - num7 * num7);
				}
				else
				{
					num5 = pedal;
					BrakeInput = pedal;
				}
			}
			else if (pedal < -0.05f)
			{
				if (forwardSpeed > 1f)
				{
					num5 = 0f - pedal;
					BrakeInput = 0f - pedal;
				}
				else
				{
					ThrottleInput = (0f - pedal) * 0.5f;
					num4 = pedal * Mathf.Clamp01(1f + forwardSpeed / 5f);
				}
			}
			else
			{
				num5 = 0.04f;
			}
			if (!flag2)
			{
				num4 = 0f;
				ThrottleInput = 0f;
			}
			float num8 = DriveTorque * num4 * num * (num4 > 0f ? powerMul : 1f);
			for (int i = 0; i < wheels.Length; i++)
			{
				bool flag3 = i >= 2;
				wheels[i].motorTorque = (flag3 ? num8 : 0f);
				float num9 = num5 * 7000f;
				if (flag && flag3)
				{
					num9 = Mathf.Max(num9, 10500f);
				}
				wheels[i].brakeTorque = num9;
			}
			// 走る向きと逆に、空気の抵抗とタイヤが転がる抵抗をかける（止まりかけでは揺れないようにかけない）
			Vector3 vel = Body.linearVelocity;
			float sp = vel.magnitude;
			if (sp > 0.5f)
			{
				bool grounded = false;
				for (int i = 0; i < wheels.Length; i++) grounded |= wheels[i].isGrounded;
				float resist = AirDrag * sp * sp + (grounded ? RollResistance * Body.mass * 9.81f : 0f);
				Body.AddForce(-vel / sp * resist, ForceMode.Force);
			}
			if (!ControlEnabled || State == null)
			{
				return;
			}
			float num10 = 0.01f + ThrottleInput * 0.065f * (Body.mass / 10000f);
			State.fuel = Mathf.Max(0f, State.fuel - num10 * FuelScale * fuelUseMul * fixedDeltaTime);
			Vector3 linearVelocity = Body.linearVelocity;
			if (hasLastVelocity)
			{
				float num11 = Mathf.Min(((linearVelocity - lastVelocity) / fixedDeltaTime).magnitude, 30f);
				if (Time.time >= joltGraceUntil && Cargo.Jolt(num11, fixedDeltaTime))
				{
					// 自動運転（テスト用）のときだけ記録する
					if (Autopilot && Time.time - lastJoltLog > 1f)
					{
						lastJoltLog = Time.time;
						Debug.Log("[Incident] 急な揺れ " + num11.ToString("F1") + " m/s²  位置 " + transform.position.ToString("F0") + "  " + SpeedKmh.ToString("F0") + " km/h" + (Autopilot ? "（自動運転）" : "") + AutoInfo());
					}
				}
			}
			// 揺れに弱い荷物（精密機器など）：急ブレーキ・急ハンドルでも傷む
			if (!hasLastVelocity || Time.time < joltGraceUntil) Cargo.ResetSway();
			else
			{
				float sway = Cargo.Sway((linearVelocity - lastVelocity) / fixedDeltaTime, fixedDeltaTime);
				if (sway > 0f) Raise("急な動きで荷物が揺れた！ 荷物 -" + sway.ToString("F0") + "%");
			}
			lastVelocity = linearVelocity;
			hasLastVelocity = true;
		}

		private void AutoDrive(out float steerIn, out float pedal)
		{
			Vector3 vector = base.transform.position + base.transform.forward * 3.6f;
			float num = float.MaxValue;
			int num2 = Mathf.Max(0, autoIndex - 2);
			int num3 = Mathf.Min(AutoRoute.Length - 1, autoIndex + 40);
			for (int i = num2; i <= num3; i++)
			{
				float sqrMagnitude = (AutoRoute[i] - vector).sqrMagnitude;
				if (sqrMagnitude < num)
				{
					num = sqrMagnitude;
					autoIndex = i;
				}
			}
			float num4 = Mathf.Max(0f, ForwardSpeed);
			int num5 = Mathf.Clamp(Mathf.RoundToInt((7f + num4 * 0.7f) / 5f), 2, 12);
			Vector3 to = AutoRoute[Mathf.Min(AutoRoute.Length - 1, autoIndex + num5)] - vector;
			to.y = 0f;
			Vector3 forward = base.transform.forward;
			forward.y = 0f;
			float num6 = Vector3.SignedAngle(forward, to, Vector3.up);
			float num7 = Mathf.Lerp(35f, 2.6f, Mathf.Pow(Mathf.InverseLerp(0f, 41.7f, num4), 0.45f));
			steerIn = Mathf.Clamp(num6 / num7, -1f, 1f);
			float a = 30f;
			int num8 = Mathf.Min(AutoRoute.Length - 1, autoIndex + 30);
			for (int j = autoIndex; j <= num8; j++)
			{
				float num9 = ((AutoSpeed != null && j < AutoSpeed.Length) ? AutoSpeed[j] : 19f);
				float num10 = Mathf.Max(0f, (float)(j - autoIndex) * 5f - 4f);
				a = Mathf.Min(a, Mathf.Sqrt(num9 * num9 + 4.4f * num10));
			}
			float num11 = Vector3.Distance(base.transform.position, AutoRoute[AutoRoute.Length - 1]);
			a = Mathf.Min(a, Mathf.Sqrt(4.4f * Mathf.Max(0f, num11 - 2f)));
			if (num11 < 3f)
			{
				a = 0f;
			}
			if (AutoStopIndex != null)
			{
				for (int k = 0; k < AutoStopIndex.Length; k++)
				{
					int num12 = AutoStopIndex[k];
					if (num12 >= autoIndex - 1 && num12 <= autoIndex + 14)
					{
						float num13 = Vector3.Distance(vector, AutoRoute[num12]) - 1.4f;
						if (num12 < autoIndex)
						{
							num13 = 0f - num13;
						}
						if (!(num13 < -0.5f) && !(AutoStopSignal[k] == null) && !AutoStopSignal[k].CanGo(AutoStopAxis[k], num13))
						{
							a = Mathf.Min(a, (num13 < 1f) ? 0f : Mathf.Sqrt(6f * (num13 - 1f)));
						}
					}
				}
			}
			if (Physics.Raycast(base.transform.position + base.transform.up * 1.2f + base.transform.forward * 5.2f, base.transform.forward, out var hitInfo, 40f, -1, QueryTriggerInteraction.Ignore) && hitInfo.rigidbody != null && hitInfo.rigidbody != Body)
			{
				a = Mathf.Min(a, Mathf.Sqrt(6f * Mathf.Max(0f, hitInfo.distance - 6f)));
			}
			float num14 = a - num4;
			pedal = Mathf.Clamp(num14 * 0.6f, -1f, 1f);
			if (a <= 0.05f)
			{
				pedal = ((num4 > 0.3f) ? (-1f) : 0f);
			}
			else if (pedal < 0f && num14 > -1.5f)
			{
				pedal = 0f;
			}
		}

		private void Update()
		{
			if (!ReplayDriven)   // リプレイの再生中は ReplayPlayer が車輪の見た目を置く
			{
				for (int i = 0; i < wheels.Length; i++)
				{
					wheels[i].GetWorldPose(out var pos, out var quat);
					// 停めているあいだ（物理を止めている）はサスペンションが伸びきって、タイヤが床に沈む。走っているときの高さに置く
					if (Body.isKinematic) pos = transform.TransformPoint(wheels[i].transform.localPosition + Vector3.down * 0.075f);
					wheelVisuals[i].SetPositionAndRotation(pos, quat);
				}
			}
			UpdateCabin(Time.deltaTime);
		}

		private void OnCollisionEnter(Collision c)
		{
			if (State == null || !ControlEnabled)
			{
				return;
			}
			bool flag = c.collider.GetComponentInParent<TrafficCar>() != null;
			bool flag2 = c.collider.GetComponentInParent<RivalTruck>() != null;
			bool flag3 = c.collider.GetComponentInParent<Obstacle>() != null;
			if (flag || flag3 || flag2)
			{
				float num = c.impulse.magnitude / Body.mass;
				if (!(num < 0.4f))
				{
					float num2 = Mathf.Clamp(num * 5f, 0.5f, 40f);
					State.damage = Mathf.Min(100f, State.damage + num2);
					Cargo.Hit(num);
					string text = (flag2 ? "銀河丸と接触！" : (flag ? "一般車と接触！" : "接触！"));
					Raise(text + " 車両損傷 +" + num2.ToString("F0") + "%");
				}
			}
		}

		private void OnTriggerEnter(Collider other)
		{
			if (State == null || !ControlEnabled)
			{
				return;
			}
			MissZone miss = other.GetComponent<MissZone>();
			if (miss != null)
			{
				MissedExit = true;
				MissReason = miss.reason;
				return;
			}
			BumpZone component = other.GetComponent<BumpZone>();
			if (component == null || Time.time - component.lastHitTime < 1.5f)
			{
				return;
			}
			component.lastHitTime = Time.time;
			float speedKmh = SpeedKmh;
			bool flag = false;
			if (Clearance < component.requiredClearance && speedKmh > component.lowCarSafeKmh)
			{
				// 低いほど大きく傷む（15cm 足りないときを 1 とする）
				float depth = Mathf.Clamp((component.requiredClearance - Clearance) / 0.15f, 0.2f, 1.4f);
				float num = Mathf.Clamp((speedKmh - component.lowCarSafeKmh) * 0.25f * depth, 1f, 20f);
				State.damage = Mathf.Min(100f, State.damage + num);
				Body.linearVelocity *= 0.8f;
				Raise(component.label + "で底を擦った！ 車両損傷 +" + num.ToString("F0") + "%（車高が低い車は徐行）");
				flag = true;
			}
			float num2 = Cargo.Bump(speedKmh, component.cargoSafeKmh);
			if (num2 > 0f && !flag)
			{
				Raise(component.label + "で荷物が跳ねた！ 荷物 -" + num2.ToString("F0") + "%");
			}
			float num3 = component.kick * Mathf.Clamp01(speedKmh / 40f);
			if (num3 > 0.01f)
			{
				Body.AddForce(Vector3.up * num3, ForceMode.VelocityChange);
			}
		}

		private void OnTriggerStay(Collider other)
		{
			if (other.GetComponent<DeliveryZone>() != null)
			{
				LastDeliveryZoneTime = Time.time;
			}
		}

		private float lastJoltLog = -10f;

		// 車を置いた直後・止めていた車を動かした直後は、着地の揺れを荷物の傷みに数えない
		private float joltGraceUntil;

		/// <summary>自動運転の調べ用：道順の何点目か・その点までのずれ・目標の速さ。</summary>
		private string AutoInfo()
		{
			if (!Autopilot || AutoRoute == null || AutoRoute.Length == 0) return "";
			int i = Mathf.Clamp(autoIndex, 0, AutoRoute.Length - 1);
			Vector3 d = AutoRoute[i] - transform.position;
			float sp = (AutoSpeed != null && i < AutoSpeed.Length) ? AutoSpeed[i] * 3.6f : -1f;
			return "  道順 " + i + "/" + AutoRoute.Length + " 点 " + AutoRoute[i].ToString("F0") + " ずれ " + new Vector2(d.x, d.z).magnitude.ToString("F1") + "m 目標 " + sp.ToString("F0") + " km/h";
		}

		private void Raise(string message)
		{
			// 損傷・荷物の減り方を後から追えるように、起きた場所と速さも記録する
			Debug.Log("[Incident] " + message + "  位置 " + transform.position.ToString("F0") + "  " + SpeedKmh.ToString("F0") + " km/h" + (Autopilot ? "（自動運転）" : "") + AutoInfo());
			if (this.Incident != null)
			{
				this.Incident(message);
			}
		}
	}
}

