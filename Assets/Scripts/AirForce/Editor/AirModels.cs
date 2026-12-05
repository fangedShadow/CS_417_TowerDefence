using System.Collections.Generic;
using UnityEngine;

namespace TowerDefence.AirForce.EditorTools
{
    // Palette used by the procedural models. Filled by AirForceBuilder.
    public sealed class AirPalette
    {
        public Material White, Grey, Dark, Glass, Rotor, Glow, Shield;
        public Material EnemyRed, EnemyBlack, EnemyGlow, EnemyGlass;
        public Material[] Level = new Material[4];
        public Material Gunship, Bomber, Aegis, Radar;
    }

    // Results the builder needs to wire components after building a model.
    public sealed class ModelParts
    {
        public GameObject Root;
        public Transform Body;
        public readonly List<Transform> Rotors = new List<Transform>();
        public readonly List<Transform> Muzzles = new List<Transform>();
        public Transform Dish, Ring, Dome;
    }

    // Simple, readable primitive-built models for the 16 Sky structures and 5 enemy aircraft.
    // Every level adds visible parts and a level-coloured band (grey, blue, purple, gold).
    public static class AirModels
    {
        public static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Vector3 euler, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        public static Transform Empty(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static ModelParts Begin(string name, float bodyScale)
        {
            var parts = new ModelParts { Root = new GameObject(name) };
            parts.Body = Empty(parts.Root.transform, "Body", Vector3.zero);
            parts.Body.localScale = Vector3.one * bodyScale;
            return parts;
        }

        private static Transform Rotor(ModelParts parts, Transform parent, Vector3 position, int blades, float length, Material material)
        {
            var rotor = Empty(parent, "Rotor", position);
            for (int i = 0; i < blades; i++)
                Part(rotor, PrimitiveType.Cube, "Blade" + i, Vector3.zero, new Vector3(length, .04f, .2f), new Vector3(0, 180f / blades * i, 0), material);
            parts.Rotors.Add(rotor);
            return rotor;
        }

        private static void Muzzle(ModelParts parts, Transform parent, Vector3 position)
        {
            parts.Muzzles.Add(Empty(parent, "Muzzle" + parts.Muzzles.Count, position));
        }

        // ---------------- Sky structures ----------------
        public static ModelParts Gunship(int level, AirPalette p)
        {
            var m = Begin("Sky_Gunship_L" + level, 1 + .1f * (level - 1));
            var b = m.Body;
            var band = p.Level[level - 1];
            Part(b, PrimitiveType.Capsule, "Fuselage", Vector3.zero, new Vector3(.9f, 1.3f, .9f), new Vector3(90, 0, 0), p.White);
            Part(b, PrimitiveType.Cylinder, "LevelBand", new Vector3(0, 0, -.25f), new Vector3(.95f, .12f, .95f), new Vector3(90, 0, 0), band);
            Part(b, PrimitiveType.Sphere, "Cockpit", new Vector3(0, .18f, .95f), new Vector3(.72f, .6f, .8f), Vector3.zero, p.Glass);
            Part(b, PrimitiveType.Cube, "TailBoom", new Vector3(0, .12f, -1.9f), new Vector3(.22f, .22f, 1.8f), Vector3.zero, p.Grey);
            Part(b, PrimitiveType.Cube, "TailFin", new Vector3(0, .45f, -2.65f), new Vector3(.07f, .65f, .45f), Vector3.zero, p.Gunship);
            Part(b, PrimitiveType.Cube, "SkidL", new Vector3(-.5f, -.78f, 0), new Vector3(.07f, .07f, 1.8f), Vector3.zero, p.Dark);
            Part(b, PrimitiveType.Cube, "SkidR", new Vector3(.5f, -.78f, 0), new Vector3(.07f, .07f, 1.8f), Vector3.zero, p.Dark);
            Part(b, PrimitiveType.Cube, "StrutF", new Vector3(0, -.62f, .5f), new Vector3(1.0f, .06f, .06f), Vector3.zero, p.Dark);
            Part(b, PrimitiveType.Cube, "StrutB", new Vector3(0, -.62f, -.5f), new Vector3(1.0f, .06f, .06f), Vector3.zero, p.Dark);
            Part(b, PrimitiveType.Cylinder, "Mast", new Vector3(0, .75f, 0), new Vector3(.14f, .15f, .14f), Vector3.zero, p.Dark);
            Rotor(m, b, new Vector3(0, .95f, 0), level <= 2 ? 2 : level == 3 ? 3 : 4, 4.2f, p.Rotor);
            Part(b, PrimitiveType.Sphere, "ChinTurret", new Vector3(0, -.48f, 1.0f), new Vector3(.38f, .38f, .38f), Vector3.zero, p.Dark);
            int barrels = level >= 4 ? 3 : level >= 2 ? 2 : 1;
            for (int i = 0; i < barrels; i++)
            {
                float x = (i - (barrels - 1) * .5f) * .14f;
                Part(b, PrimitiveType.Cube, "Barrel" + i, new Vector3(x, -.5f, 1.5f), new Vector3(.07f, .07f, .9f), Vector3.zero, p.Dark);
                Muzzle(m, b, new Vector3(x, -.5f, 1.98f));
            }
            if (level >= 3)
            {
                Part(b, PrimitiveType.Cube, "StubWings", new Vector3(0, -.15f, .3f), new Vector3(1.8f, .06f, .4f), Vector3.zero, p.Grey);
                Part(b, PrimitiveType.Cylinder, "PodL", new Vector3(-.8f, -.25f, .35f), new Vector3(.26f, .42f, .26f), new Vector3(90, 0, 0), p.Gunship);
                Part(b, PrimitiveType.Cylinder, "PodR", new Vector3(.8f, -.25f, .35f), new Vector3(.26f, .42f, .26f), new Vector3(90, 0, 0), p.Gunship);
                Muzzle(m, b, new Vector3(-.8f, -.25f, .8f));
                Muzzle(m, b, new Vector3(.8f, -.25f, .8f));
            }
            if (level >= 4)
                Part(b, PrimitiveType.Sphere, "CommandBeacon", new Vector3(0, .45f, -.7f), new Vector3(.22f, .22f, .22f), Vector3.zero, p.Glow);
            return m;
        }

        public static ModelParts Bomber(int level, AirPalette p)
        {
            var m = Begin("Sky_Bomber_L" + level, 1 + .1f * (level - 1));
            var r = m.Root.transform;
            var b = m.Body;
            Part(r, PrimitiveType.Cylinder, "HoverPad", new Vector3(0, -1.05f, 0), new Vector3(2.6f, .08f, 2.6f), Vector3.zero, p.Dark);
            Part(r, PrimitiveType.Cylinder, "PadGlow", new Vector3(0, -1.0f, 0), new Vector3(2.75f, .02f, 2.75f), Vector3.zero, p.Bomber);
            Part(b, PrimitiveType.Capsule, "Fuselage", Vector3.zero, new Vector3(.8f, 1.7f, .8f), new Vector3(90, 0, 0), p.Grey);
            Part(b, PrimitiveType.Cylinder, "LevelBand", new Vector3(0, 0, -.6f), new Vector3(.85f, .1f, .85f), new Vector3(90, 0, 0), p.Level[level - 1]);
            Part(b, PrimitiveType.Sphere, "Cockpit", new Vector3(0, .25f, 1.2f), new Vector3(.5f, .35f, .6f), Vector3.zero, p.Glass);
            Part(b, PrimitiveType.Cube, "Wings", new Vector3(0, 0, .1f), new Vector3(4.4f, .1f, 1.0f), Vector3.zero, p.Grey);
            Part(b, PrimitiveType.Cube, "WingTipL", new Vector3(-2.2f, 0, .1f), new Vector3(.3f, .12f, 1.02f), Vector3.zero, p.Bomber);
            Part(b, PrimitiveType.Cube, "WingTipR", new Vector3(2.2f, 0, .1f), new Vector3(.3f, .12f, 1.02f), Vector3.zero, p.Bomber);
            Part(b, PrimitiveType.Cube, "Stabiliser", new Vector3(0, .1f, -1.5f), new Vector3(1.6f, .08f, .5f), Vector3.zero, p.Grey);
            Part(b, PrimitiveType.Cube, "Fin", new Vector3(0, .45f, -1.5f), new Vector3(.08f, .7f, .6f), Vector3.zero, p.Bomber);
            var engines = level >= 3 ? new[] { -1.7f, -.8f, .8f, 1.7f } : new[] { -1.1f, 1.1f };
            foreach (float x in engines)
            {
                Part(b, PrimitiveType.Cylinder, "Engine", new Vector3(x, -.15f, .35f), new Vector3(.32f, .45f, .32f), new Vector3(90, 0, 0), p.Dark);
                Part(b, PrimitiveType.Sphere, "Exhaust", new Vector3(x, -.15f, -.12f), new Vector3(.22f, .22f, .1f), Vector3.zero, p.Glow);
            }
            var racks = level >= 3 ? new[] { -1.35f, -.55f, .55f, 1.35f } : level >= 2 ? new[] { -1.35f, 1.35f } : new[] { 0f };
            foreach (float x in racks)
            {
                Part(b, PrimitiveType.Capsule, "Missile", new Vector3(x, -.3f, .55f), new Vector3(.12f, .3f, .12f), new Vector3(90, 0, 0), p.Bomber);
                Muzzle(m, b, new Vector3(x, -.3f, .95f));
            }
            if (level >= 4)
                Part(b, PrimitiveType.Sphere, "TargetingDome", new Vector3(0, .45f, .2f), new Vector3(.5f, .25f, .5f), Vector3.zero, p.Glow);
            return m;
        }

        public static ModelParts Aegis(int level, AirPalette p)
        {
            var m = Begin("Sky_Aegis_L" + level, 1 + .08f * (level - 1));
            var b = m.Body;
            Part(b, PrimitiveType.Cylinder, "Core", Vector3.zero, new Vector3(1.8f, .55f, 1.8f), Vector3.zero, p.Dark);
            Part(b, PrimitiveType.Cylinder, "LevelBand", new Vector3(0, .3f, 0), new Vector3(1.85f, .06f, 1.85f), Vector3.zero, p.Level[level - 1]);
            Part(b, PrimitiveType.Sphere, "EmitterDome", new Vector3(0, .5f, 0), new Vector3(1.3f, .7f, 1.3f), Vector3.zero, p.Aegis);
            Part(b, PrimitiveType.Cylinder, "Keel", new Vector3(0, -.6f, 0), new Vector3(1.0f, .45f, 1.0f), Vector3.zero, p.Grey);
            Part(b, PrimitiveType.Sphere, "KeelGlow", new Vector3(0, -1.05f, 0), new Vector3(.5f, .5f, .5f), Vector3.zero, p.Glow);
            int plates = 3 + level;
            for (int i = 0; i < plates; i++)
            {
                float a = i * 360f / plates;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Part(b, PrimitiveType.Cube, "ArmorPlate" + i, dir * 1.0f, new Vector3(.9f, .5f, .15f), new Vector3(0, a, 0), p.White);
            }
            m.Ring = Empty(b, "Ring", Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Part(m.Ring, PrimitiveType.Cube, "RingSegment" + i, dir * 1.6f, new Vector3(.35f, .08f, .12f), new Vector3(0, a + 90, 0), p.Aegis);
            }
            for (int i = 0; i < level; i++)
            {
                float a = i * 360f / level + 45;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward * .5f;
                Part(b, PrimitiveType.Cylinder, "Launcher" + i, dir + Vector3.up * .8f, new Vector3(.15f, .2f, .15f), Vector3.zero, p.Grey);
                Muzzle(m, b, dir + Vector3.up * 1.05f);
            }
            m.Dome = Part(b, PrimitiveType.Sphere, "ShieldDome", Vector3.zero, Vector3.one * (3.0f + .2f * level), Vector3.zero, p.Shield);
            m.Dome.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return m;
        }

        public static ModelParts Radar(int level, AirPalette p)
        {
            var m = Begin("Sky_Radar_L" + level, 1 + .08f * (level - 1));
            var b = m.Body;
            Part(b, PrimitiveType.Sphere, "Envelope", new Vector3(0, .3f, 0), new Vector3(1.5f, 1.2f, 3.4f), Vector3.zero, p.White);
            Part(b, PrimitiveType.Cylinder, "LevelBand", new Vector3(0, .3f, .3f), new Vector3(1.56f, .1f, 1.26f), new Vector3(90, 0, 0), p.Level[level - 1]);
            Part(b, PrimitiveType.Cube, "FinVertical", new Vector3(0, .55f, -1.6f), new Vector3(.06f, .8f, .7f), Vector3.zero, p.Radar);
            Part(b, PrimitiveType.Cube, "FinHorizontal", new Vector3(0, .3f, -1.6f), new Vector3(1.4f, .06f, .6f), Vector3.zero, p.Radar);
            Part(b, PrimitiveType.Cube, "Gondola", new Vector3(0, -.45f, .1f), new Vector3(.6f, .35f, 1.1f), Vector3.zero, p.Grey);
            Part(b, PrimitiveType.Cube, "GondolaWindows", new Vector3(0, -.42f, .1f), new Vector3(.62f, .1f, .9f), Vector3.zero, p.Glow);
            m.Dish = Empty(b, "Dish", new Vector3(0, .95f, 0));
            Part(m.Dish, PrimitiveType.Cylinder, "Pedestal", Vector3.zero, new Vector3(.12f, .22f, .12f), Vector3.zero, p.Dark);
            Part(m.Dish, PrimitiveType.Cylinder, "Reflector", new Vector3(0, .35f, .15f), new Vector3(1.2f + .1f * level, .04f, 1.2f + .1f * level), new Vector3(60, 0, 0), p.White);
            Part(m.Dish, PrimitiveType.Sphere, "Emitter", new Vector3(0, .5f, .45f), new Vector3(.16f, .16f, .16f), Vector3.zero, p.Glow);
            if (level >= 3)
                Part(m.Dish, PrimitiveType.Cube, "Antenna", new Vector3(0, .12f, 0), new Vector3(1.8f, .06f, .12f), Vector3.zero, p.Radar);
            if (level >= 4)
                Part(b, PrimitiveType.Cylinder, "Halo", new Vector3(0, 1.0f, 0), new Vector3(1.5f, .02f, 1.5f), Vector3.zero, p.Glow);
            return m;
        }

        // ---------------- Enemy aircraft ----------------
        public static ModelParts ScoutDrone(AirPalette p)
        {
            var m = Begin("Enemy_ScoutDrone", 1);
            var b = m.Body;
            Part(b, PrimitiveType.Cube, "Hub", Vector3.zero, new Vector3(.55f, .14f, .55f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "ArmA", Vector3.zero, new Vector3(1.2f, .05f, .08f), new Vector3(0, 45, 0), p.EnemyRed);
            Part(b, PrimitiveType.Cube, "ArmB", Vector3.zero, new Vector3(1.2f, .05f, .08f), new Vector3(0, -45, 0), p.EnemyRed);
            foreach (var c in new[] { new Vector3(.42f, .08f, .42f), new Vector3(-.42f, .08f, .42f), new Vector3(.42f, .08f, -.42f), new Vector3(-.42f, .08f, -.42f) })
                Rotor(m, b, c, 2, .55f, p.Rotor);
            Part(b, PrimitiveType.Sphere, "Eye", new Vector3(0, -.05f, .3f), new Vector3(.18f, .18f, .18f), Vector3.zero, p.EnemyGlow);
            return m;
        }

        public static ModelParts StrikeFighter(AirPalette p)
        {
            var m = Begin("Enemy_StrikeFighter", 1);
            var b = m.Body;
            Part(b, PrimitiveType.Capsule, "Fuselage", Vector3.zero, new Vector3(.45f, 1.2f, .45f), new Vector3(90, 0, 0), p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "Wing", new Vector3(0, 0, -.3f), new Vector3(2.0f, .06f, 1.0f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "WingTipL", new Vector3(-1.0f, 0, -.3f), new Vector3(.2f, .08f, 1.0f), Vector3.zero, p.EnemyRed);
            Part(b, PrimitiveType.Cube, "WingTipR", new Vector3(1.0f, 0, -.3f), new Vector3(.2f, .08f, 1.0f), Vector3.zero, p.EnemyRed);
            Part(b, PrimitiveType.Sphere, "Canopy", new Vector3(0, .18f, .5f), new Vector3(.3f, .25f, .5f), Vector3.zero, p.EnemyGlass);
            Part(b, PrimitiveType.Cube, "FinL", new Vector3(-.3f, .25f, -.95f), new Vector3(.06f, .45f, .4f), new Vector3(0, 0, -15), p.EnemyRed);
            Part(b, PrimitiveType.Cube, "FinR", new Vector3(.3f, .25f, -.95f), new Vector3(.06f, .45f, .4f), new Vector3(0, 0, 15), p.EnemyRed);
            Part(b, PrimitiveType.Sphere, "Afterburner", new Vector3(0, 0, -1.2f), new Vector3(.28f, .28f, .2f), Vector3.zero, p.EnemyGlow);
            Muzzle(m, b, new Vector3(-.25f, -.05f, 1.15f));
            Muzzle(m, b, new Vector3(.25f, -.05f, 1.15f));
            return m;
        }

        public static ModelParts AttackHelicopter(AirPalette p)
        {
            var m = Begin("Enemy_AttackHelicopter", 1);
            var b = m.Body;
            Part(b, PrimitiveType.Capsule, "Fuselage", Vector3.zero, new Vector3(.8f, 1.15f, .8f), new Vector3(90, 0, 0), p.EnemyBlack);
            Part(b, PrimitiveType.Sphere, "Cockpit", new Vector3(0, .15f, .85f), new Vector3(.6f, .5f, .7f), Vector3.zero, p.EnemyGlass);
            Part(b, PrimitiveType.Cube, "TailBoom", new Vector3(0, .1f, -1.7f), new Vector3(.2f, .2f, 1.6f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "TailFin", new Vector3(0, .4f, -2.4f), new Vector3(.07f, .6f, .4f), Vector3.zero, p.EnemyRed);
            Part(b, PrimitiveType.Cube, "StubWings", new Vector3(0, -.15f, .2f), new Vector3(1.8f, .06f, .4f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cylinder, "PodL", new Vector3(-.8f, -.25f, .25f), new Vector3(.26f, .4f, .26f), new Vector3(90, 0, 0), p.EnemyRed);
            Part(b, PrimitiveType.Cylinder, "PodR", new Vector3(.8f, -.25f, .25f), new Vector3(.26f, .4f, .26f), new Vector3(90, 0, 0), p.EnemyRed);
            Part(b, PrimitiveType.Cylinder, "Mast", new Vector3(0, .7f, 0), new Vector3(.13f, .14f, .13f), Vector3.zero, p.EnemyBlack);
            Rotor(m, b, new Vector3(0, .88f, 0), 3, 3.8f, p.Rotor);
            Muzzle(m, b, new Vector3(-.8f, -.25f, .7f));
            Muzzle(m, b, new Vector3(.8f, -.25f, .7f));
            return m;
        }

        public static ModelParts HeavyBomber(AirPalette p)
        {
            var m = Begin("Enemy_HeavyBomber", 1);
            var b = m.Body;
            Part(b, PrimitiveType.Capsule, "Fuselage", Vector3.zero, new Vector3(1.1f, 2.3f, 1.1f), new Vector3(90, 0, 0), p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "Wings", new Vector3(0, 0, 0), new Vector3(6.0f, .14f, 1.4f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "WingStripe", new Vector3(0, .02f, -.4f), new Vector3(6.02f, .14f, .2f), Vector3.zero, p.EnemyRed);
            foreach (float x in new[] { -2.4f, -1.2f, 1.2f, 2.4f })
            {
                Part(b, PrimitiveType.Cylinder, "Engine", new Vector3(x, -.2f, .3f), new Vector3(.4f, .5f, .4f), new Vector3(90, 0, 0), p.EnemyRed);
                Part(b, PrimitiveType.Sphere, "EngineGlow", new Vector3(x, -.2f, -.25f), new Vector3(.28f, .28f, .1f), Vector3.zero, p.EnemyGlow);
            }
            Part(b, PrimitiveType.Cube, "Tail", new Vector3(0, .2f, -2.0f), new Vector3(2.2f, .1f, .7f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "Fin", new Vector3(0, .6f, -2.0f), new Vector3(.1f, 1.0f, .8f), Vector3.zero, p.EnemyRed);
            Part(b, PrimitiveType.Sphere, "BombBay", new Vector3(0, -.5f, 0), new Vector3(.6f, .25f, 1.4f), Vector3.zero, p.EnemyGlow);
            return m;
        }

        public static ModelParts SkyFortress(AirPalette p)
        {
            var m = Begin("Enemy_SkyFortress", 1);
            var b = m.Body;
            Part(b, PrimitiveType.Sphere, "Hull", Vector3.zero, new Vector3(4.2f, 1.6f, 6.5f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cylinder, "HullBand", Vector3.zero, new Vector3(4.3f, .15f, 6.6f), Vector3.zero, p.EnemyRed);
            Part(b, PrimitiveType.Cube, "Bridge", new Vector3(0, .85f, 1.4f), new Vector3(1.4f, .5f, 1.2f), Vector3.zero, p.EnemyBlack);
            Part(b, PrimitiveType.Cube, "BridgeGlow", new Vector3(0, .9f, 2.0f), new Vector3(1.2f, .15f, .05f), Vector3.zero, p.EnemyGlow);
            foreach (var c in new[] { new Vector3(2.7f, 0, 2.0f), new Vector3(-2.7f, 0, 2.0f), new Vector3(2.7f, 0, -2.0f), new Vector3(-2.7f, 0, -2.0f) })
            {
                Part(b, PrimitiveType.Cube, "Pylon", c * .6f, new Vector3(Mathf.Abs(c.x) * .9f, .15f, .3f), Vector3.zero, p.EnemyBlack);
                Part(b, PrimitiveType.Cylinder, "Duct", c, new Vector3(1.8f, .3f, 1.8f), Vector3.zero, p.EnemyRed);
                Rotor(m, b, c + Vector3.up * .05f, 3, 1.6f, p.Rotor);
            }
            foreach (var c in new[] { new Vector3(1.2f, .55f, 2.6f), new Vector3(-1.2f, .55f, 2.6f), new Vector3(1.4f, -.5f, -1.0f), new Vector3(-1.4f, -.5f, -1.0f) })
            {
                Part(b, PrimitiveType.Sphere, "Turret", c, new Vector3(.5f, .5f, .5f), Vector3.zero, p.EnemyBlack);
                Part(b, PrimitiveType.Cube, "TurretBarrel", c + new Vector3(0, 0, .45f), new Vector3(.1f, .1f, .7f), Vector3.zero, p.EnemyBlack);
                Muzzle(m, b, c + new Vector3(0, 0, .85f));
            }
            Part(b, PrimitiveType.Sphere, "Core", new Vector3(0, -.7f, 0), new Vector3(1.2f, .5f, 1.6f), Vector3.zero, p.EnemyGlow);
            return m;
        }
    }
}
