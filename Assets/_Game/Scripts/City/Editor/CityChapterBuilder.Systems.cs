using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace City.Building
{
    public static partial class CityChapterBuilder
    {
        // ------------------------------------------------------------------ the patrol truck

        private static PatrolTruck BuildTruck()
        {
            var parts = new VehicleParts();
            var k = Kit();
            Color paint = new Color(0.2f, 0.22f, 0.19f);
            CityVehicles.PatrolTruck(k, paint, parts);

            var rootGo = new GameObject("Patrol truck");
            rootGo.transform.SetParent(root, false);
            rootGo.transform.position = new Vector3(140f, RoadY, FarLane);
            var truck = rootGo.AddComponent<PatrolTruck>();

            GameObject body = Place("Body", rootGo.transform, k, rootGo.transform.position, Quaternion.identity, isStatic: false);
            // The body pivots at the rear axles' height so braking dips the nose.
            List<Transform> wheels = Wheels(rootGo.transform, parts, false, true);

            // Searchlight turret head on the cab roof.
            var rig = new GameObject("Searchlight");
            rig.transform.SetParent(body.transform, false);
            rig.transform.localPosition = parts.Searchlight + Vector3.up * 0.55f;
            var hk = Kit();
            CityVehicles.SearchlightHead(hk);
            GameObject head = Place("Searchlight head", rig.transform, hk, rig.transform.position, Quaternion.identity, isStatic: false);
            Light spot = SpotLight("Searchlight lamp", head.transform, head.transform.position + head.transform.forward * 0.3f, head.transform.rotation,
                new Color(0.86f, 0.92f, 1f), 9f, 30f, 24f, LightShadows.Hard, LightRenderMode.ForcePixel);
            spot.shadowResolution = LightShadowResolution.Medium;
            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(head.transform, false);
            beamGo.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            beamGo.AddComponent<MeshFilter>();
            var beam = beamGo.AddComponent<MeshRenderer>();
            beam.sharedMaterial = CityAssets.Glow("Searchlight beam", "Beam", new Color(0.62f, 0.68f, 0.78f) * 2.4f, 0.7f);
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            var lens = GlowCard("Searchlight flare", head.transform, CityAssets.Glow("Flare", "Glow", new Color(0.85f, 0.9f, 1f) * 1.6f),
                head.transform.position + head.transform.forward * 0.32f, head.transform.rotation, new Vector2(1.6f, 1.6f), Color.white);
            var sl = rig.AddComponent<Searchlight>();
            SetRef(sl, "head", head.transform);
            SetRef(sl, "lamp", spot);
            SetRef(sl, "beam", beam);
            SetFloat(sl, "beamLength", 26f);

            // Headlights: two spots, flares and faint cones; tail lights glow red and brighten when braking.
            var heads = new List<Light>();
            var flare = CityAssets.Glow("Headlight flare", "Glow", new Color(1f, 0.94f, 0.82f) * 1.4f);
            var headCone = CityAssets.Glow("Headlight cone", "Beam", new Color(1f, 0.92f, 0.8f) * 0.5f, 1.1f);
            foreach (Vector3 h in parts.Headlights)
            {
                Vector3 w = body.transform.TransformPoint(h);
                heads.Add(SpotLight("Headlight", body.transform, w, Quaternion.Euler(8f, 90f, 0f), new Color(1f, 0.93f, 0.8f), 2.4f, 18f, 55f, LightShadows.None));
                GlowCard("Headlight flare", body.transform, flare, w + Vector3.right * 0.05f, Quaternion.Euler(0f, -90f, 0f), new Vector2(0.9f, 0.9f), Color.white);
                GlowCone("Headlight beam", body.transform, headCone, w, Quaternion.Euler(6f, 90f, 0f), 34f, 9f, Color.white);
            }
            var brake = new List<Renderer>();
            var tail = CityAssets.Glow("Tail", "Glow", Color.white);
            foreach (Vector3 t in parts.Taillights)
            {
                Vector3 w = body.transform.TransformPoint(t);
                brake.Add(GlowCard("Tail glow", body.transform, tail, w - Vector3.right * 0.04f, Quaternion.Euler(0f, 90f, 0f), new Vector2(0.7f, 0.5f), Color.white));
            }
            // A red beacon turning on the roof.
            var beacon = GlowCard("Beacon", body.transform, CityAssets.Glow("Beacon", "Glow", new Color(1f, 0.1f, 0.05f) * 2f),
                body.transform.TransformPoint(parts.Beacon + Vector3.up * 0.05f), Quaternion.identity, new Vector2(0.8f, 0.8f), Color.white);
            beacon.gameObject.AddComponent<Blinker>().Configure(beacon, null, 0.9f, 0.4f, 0f, new Color(1f, 0.1f, 0.05f) * 2f);

            // Diesel and tyres, exhaust and spray.
            AudioSource engine = Sound(body, CitySfx.Load("DieselLoop"), 0.9f, 6f, 75f, true);
            engine.rolloffMode = AudioRolloffMode.Logarithmic;
            engine.minDistance = 7f;
            engine.priority = 40;
            var tyreGo = new GameObject("Tyres");
            tyreGo.transform.SetParent(rootGo.transform, false);
            AudioSource tyres = Sound(tyreGo, CitySfx.Load("TyresWet"), 0f, 4f, 45f, true);
            ParticleSystem exhaust = Exhaust(body.transform, body.transform.TransformPoint(parts.Exhaust));
            var sprays = new List<ParticleSystem>();
            foreach (var w in parts.Wheels)
                if (w.center.x < 0f)
                    sprays.Add(Spray(rootGo.transform, rootGo.transform.TransformPoint(new Vector3(w.center.x - 0.4f, 0.15f, w.center.z))));

            SetRef(truck, "body", body.transform);
            SetArray(truck, "wheels", wheels);
            SetFloat(truck, "wheelRadius", 0.56f);
            SetRef(truck, "searchlight", sl);
            SetArray(truck, "headlights", heads);
            SetArray(truck, "brakeGlows", brake);
            SetRef(truck, "engine", engine);
            SetRef(truck, "tyres", tyres);
            SetRef(truck, "exhaust", exhaust);
            SetArray(truck, "spray", sprays);
            return truck;
        }

        private static ParticleSystem Exhaust(Transform parent, Vector3 at)
        {
            var go = new GameObject("Exhaust");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 2.6f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startColor = new Color(0.2f, 0.21f, 0.22f, 0.55f);
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 4f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = CityAssets.Particle("Exhaust", "Smoke", false);
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private static ParticleSystem Spray(Transform parent, Vector3 at)
        {
            var go = new GameObject("Wheel spray");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.startColor = new Color(0.7f, 0.74f, 0.8f, 0.35f);
            main.gravityModifier = 1.2f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25f;
            shape.radius = 0.2f;
            shape.rotation = new Vector3(-35f, -90f, 0f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.08f;
            r.sharedMaterial = CityAssets.Particle("Spray", "RainStreak", true);
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ level systems

        private static StreetPatrol builtPatrol;
        private static CityDetection builtDetection;
        private static Transform builtLevel;

        private static void BuildSystems(PatrolTruck truck)
        {
            var level = new GameObject("City level");
            level.transform.SetParent(root, false);
            level.AddComponent<LevelEntrance>();
            level.AddComponent<CityLook>();

            // Checkpoints 1..6 (the later ones are placed where their beats begin).
            Transform marks = Group("Checkpoints", level.transform);
            var spots = new[]
            {
                new Vector3(-10.4f, DuctFloorY + HeroPivot + 0.02f, 0f),   // 1 vent exit
                new Vector3(75.5f, HeroPivot + 0.02f, 0f),                 // 2 after the patrol street
                new Vector3(101.6f, HeroPivot + 0.02f, 0f),                // 3 inside the apartment block
                new Vector3(104.4f, 16f + HeroPivot + 0.02f, 0f),          // 4 on its roof, before the roofs
                new Vector3(207.2f, HeroPivot + 0.02f, 0f),                // 5 before the square
                new Vector3(254f, HeroPivot + 0.02f, 0f),                  // 6 before the chase and the bridge
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var m = new GameObject($"Checkpoint {i + 1}").transform;
                m.SetParent(marks, false);
                m.position = spots[i];
                checkpointMarkers.Add(m);
            }
            var cps = level.AddComponent<CityCheckpoints>();
            SetRef(cps, "player", hero);
            SetArray(cps, "markers", checkpointMarkers);
            var gate = new GameObject("Checkpoint 2 gate").AddComponent<CityCheckpointGate>();
            gate.transform.SetParent(marks, false);
            gate.Configure(2, hero.transform, 74.5f);

            // Detection: one ring over the hero's head, the screen-edge shade, the rising tone.
            var det = new GameObject("Detection");
            det.transform.SetParent(level.transform, false);
            var detection = det.AddComponent<CityDetection>();
            var meterGo = new GameObject("Detection meter");
            meterGo.transform.SetParent(det.transform, false);
            var meter = meterGo.AddComponent<DetectionMeter>();
            SetRef(meter, "anchor", hero.transform);
            var so = new SerializedObject(meter);
            so.FindProperty("offset").vector3Value = new Vector3(0f, 2.15f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            var vignette = new GameObject("Detection vignette").AddComponent<DetectionVignette>();
            vignette.transform.SetParent(det.transform, false);
            var riser = det.AddComponent<AudioSource>();
            riser.playOnAwake = false;
            riser.spatialBlend = 0f;
            riser.clip = Resources.Load<AudioClip>("PrisonSfx/DetectionRiser");
            SetRef(detection, "meter", meter);
            SetRef(detection, "vignette", vignette);
            SetRef(detection, "riser", riser);

            // The street patrol.
            var patrol = level.AddComponent<StreetPatrol>();
            builtPatrol = patrol;
            builtDetection = detection;
            builtLevel = level.transform;
            SetRef(patrol, "truck", truck);
            SetRef(patrol, "hero", hero);
            SetRef(patrol, "detection", detection);
            SetFloat(patrol, "nearLane", NearLane);
            SetFloat(patrol, "farLane", FarLane);
            SetFloat(patrol, "introTriggerX", 12.5f);
            SetFloat(patrol, "alleyMouthX", 17.5f);
            SetFloat(patrol, "farFacadeZ", FarFrontZ);

            // Rain and the air.
            var rainGo = new GameObject("Rain");
            rainGo.transform.SetParent(root, false);
            var rain = rainGo.AddComponent<CityRain>();
            SetRef(rain, "streakMaterial", CityAssets.Particle("Rain", "RainStreak", true));
            SetRef(rain, "splashMaterial", CityAssets.Particle("Splash", "Splash", true));
            SetRef(rain, "rippleMaterial", CityAssets.Particle("Ripple", "Ripple", true));
            SetRef(rain, "follow", cam.transform);
            var rso = new SerializedObject(rain);
            var pl = rso.FindProperty("puddles");
            pl.arraySize = puddles.Count;
            for (int i = 0; i < puddles.Count; i++) pl.GetArrayElementAtIndex(i).vector3Value = puddles[i];
            var covers = new[] { new Vector3(DuctStartX - 1f, DuctMouthX - 0.2f, 99f), new Vector3(99.6f, 128.3f, 15.6f), new Vector3(274f, 290f, 3.3f) };
            var cov = rso.FindProperty("covered");
            cov.arraySize = covers.Length;
            for (int i = 0; i < covers.Length; i++) cov.GetArrayElementAtIndex(i).vector3Value = covers[i];
            rso.FindProperty("hero").objectReferenceValue = hero.transform;
            rso.ApplyModifiedPropertiesWithoutUndo();

            var amb = level.AddComponent<CityAmbience>();
            SetRef(amb, "listenerAnchor", cam.transform);
            var aso = new SerializedObject(amb);
            var ind = aso.FindProperty("indoors");
            ind.arraySize = covers.Length;
            for (int i = 0; i < covers.Length; i++) ind.GetArrayElementAtIndex(i).vector3Value = covers[i];
            aso.FindProperty("hero").objectReferenceValue = hero.transform;
            aso.ApplyModifiedPropertiesWithoutUndo();
            var scape = level.AddComponent<LevelSoundscape>();
            SetRef(scape, "music", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/Music/Levels/CorridorTension.ogg"));
            SetFloat(scape, "musicVolume", 0.14f);
            var sso = new SerializedObject(scape);
            sso.FindProperty("reverbPreset").enumValueIndex = (int)AudioReverbPreset.City;
            sso.ApplyModifiedPropertiesWithoutUndo();

            // Reflections for the wet ground: one baked probe over the alley and the street.
            var probeGo = new GameObject("Street reflections");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.position = new Vector3(35f, 3f, 4f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.size = new Vector3(130f, 30f, 40f);
            var probe2 = Object.Instantiate(probeGo, root);
            probe2.name = "Square reflections";
            probe2.transform.position = new Vector3(255f, 4f, 10f);
            probe2.GetComponent<ReflectionProbe>().size = new Vector3(110f, 30f, 60f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.intensity = 1f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            Lightmapping.BakeReflectionProbe(probe, CityAssets.GenDir + "/StreetReflections.exr");
            Lightmapping.BakeReflectionProbe(probe2.GetComponent<ReflectionProbe>(), CityAssets.GenDir + "/SquareReflections.exr");
        }
    }
}
