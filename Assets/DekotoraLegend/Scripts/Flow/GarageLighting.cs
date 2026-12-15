using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の照明と映り込み（エディターのメニューで車庫のシーンに置く：GarageDecorBuilder。ゲーム中には作らない）。
    ///   ・天井：倉庫によくある細長い LED の照明器具を列に吊り、それぞれ真下を照らす（トラックの上の 2 つだけ影を落とす）
    ///   ・シーンにある前の照明（CeilingLight・Lamp・KeyLight）は消す
    ///   ・映り込み：車庫の中を写した反射プローブ（部屋の大きさに合わせた箱の映り込み）。メッキ・塗装・床に照明の列が映る
    ///     エディターで写して画像に保存する（Custom）。トラックはゲーム中に置くので映り込みには入らない
    /// 部屋の大きさは GarageSceneBuilder の建物（幅 40m・奥行き 44m・高さ 12m、中心が原点）に合わせてある。
    /// </summary>
    public static class GarageLighting
    {
        const string BuildingName = "GarageBuilding";
        static readonly Vector3 RoomCenter = new Vector3(0f, 6f, 0f);
        static readonly Vector3 RoomSize = new Vector3(40f, 12f, 44f);
        const float FixtureY = 10.6f;   // 照明器具の高さ（天井 12m から吊る）

        static readonly Color LedColor = new Color(1f, 0.97f, 0.92f);   // 少し暖かい白（昼白色）

        /// <summary>照明器具・照明・反射プローブを置く。反射プローブを返す（写すのは呼んだ側：エディター）。</summary>
        public static ReflectionProbe Build(Transform parent)
        {
            GameObject go = new GameObject("GarageLighting");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // 建物（GarageBuilding）と同じく原点に置く
            Transform transform = go.transform;
            DisableOldLights();

            Material fixture = Prim.Mat(new Color(0.5f, 0.5f, 0.52f), 0f, 0.6f, 0.5f);
            Material led = Prim.Mat(LedColor, 6f);
            Material wire = Prim.Mat(new Color(0.15f, 0.15f, 0.16f), 0f, 0.3f, 0.3f);

            // 4 列 × 5 行。トラック（原点）の真上の 2 つだけ影を落とす
            float[] xs = { -13.5f, -4.5f, 4.5f, 13.5f };
            float[] zs = { -16f, -8f, 0f, 8f, 16f };
            foreach (float x in xs)
                foreach (float z in zs)
                {
                    Vector3 p = new Vector3(x, FixtureY, z);
                    Prim.Box("GarageFixture", transform, p + Vector3.up * 0.06f, new Vector3(0.42f, 0.1f, 3.2f), fixture);
                    Prim.Box("GarageLed", transform, p - Vector3.up * 0.005f, new Vector3(0.3f, 0.02f, 3.0f), led);
                    for (int k = -1; k <= 1; k += 2)
                        Prim.Box("GarageHanger", transform, p + new Vector3(0f, (12f - FixtureY) * 0.5f, k * 1.2f), new Vector3(0.02f, 12f - FixtureY, 0.02f), wire);
                    bool overTruck = Mathf.Abs(x) < 5f && Mathf.Abs(z) < 1f;
                    Spot(transform, p - Vector3.up * 0.1f, overTruck);
                }

            // 映り込み：部屋の大きさの箱で映す（床・壁・天井の照明が、映る位置に正しく映る）
            GameObject pg = new GameObject("GarageReflection");
            pg.transform.SetParent(transform, false);
            pg.transform.position = new Vector3(0f, 4f, 2f);   // 写す位置：トラックの少し上・前（カメラの見る高さに近く）
            ReflectionProbe probe = pg.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.resolution = 256;
            probe.hdr = true;
            probe.boxProjection = true;
            // 箱を床の下・壁の外へ少し広げ、縁でぼかさない（床や壁は箱の縁ちょうどにあるので、ぼかすと映り込みが効かず
            // まわりの映り込み（空）が出る）
            probe.size = RoomSize + new Vector3(1f, 1f, 1f);
            probe.center = RoomCenter - pg.transform.position;
            probe.blendDistance = 0f;
            probe.importance = 2;
            probe.intensity = 1f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.03f, 0.03f, 0.035f);
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 80f;
            probe.shadowDistance = 30f;
            probe.cullingMask = ~((1 << NaviMap.NaviLayer) | (1 << SignPainter.SignLayer));
            return probe;
        }

        static void Spot(Transform parent, Vector3 p, bool shadows)
        {
            GameObject go = new GameObject("GarageSpot");
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 130f;
            l.innerSpotAngle = 60f;
            l.range = 30f;
            l.intensity = 150f;
            l.color = LedColor;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows) { l.shadowStrength = 0.8f; l.shadowNearPlane = 0.5f; }
        }

        /// <summary>シーンに保存してある前の照明（天井の点光源・光る板・斜めの光）を消す。</summary>
        static void DisableOldLights()
        {
            GameObject b = GameObject.Find(BuildingName);
            if (b == null) return;
            List<GameObject> off = new List<GameObject>();
            foreach (Transform t in b.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("CeilingLight") || n.StartsWith("Lamp") || n == "KeyLight") off.Add(t.gameObject);
            }
            foreach (GameObject g in off) g.SetActive(false);
        }
    }
}
