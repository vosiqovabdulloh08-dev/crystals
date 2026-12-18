using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The yard, the fox, light, camera and sparks.
public partial class Game
{
    ParticleSystem sparks;
    Light moon;

    readonly Dictionary<(Color, float), Material> paints = new();
    Material Paint(Color color, float glow = 0)
    {
        if (paints.TryGetValue((color, glow), out var m)) return m;
        m = new Material(Resources.Load<Material>(glow > 0 ? "Glow" : "Lit"));
        m.SetColor("_BaseColor", glow > 1 ? color * 0.35f : color);      // strong glow on a bright base turns white
        if (glow > 0) m.SetColor("_EmissionColor", color * glow);
        return paints[(color, glow)] = m;
    }

    Transform Part(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Color color, Vector3 turn = default, float glow = 0)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = size;
        go.transform.localEulerAngles = turn;
        go.GetComponent<Renderer>().sharedMaterial = Paint(color, glow);
        return go.transform;
    }

    // Models made in Blender. Each material in them is named after its texture.
    readonly Dictionary<(string, float), Material> skins = new();
    Material Skin(string name, float glow = 0)
    {
        if (name == "Ink") return Paint(Palette.Shadow);
        if (name == "Shine") return Paint(Color.white, 0.9f);
        if (name == "Fur") name = "Fox";
        if (skins.TryGetValue((name, glow), out var m)) return m;
        var picture = Resources.Load<Texture2D>($"Models/{name}_Color");
        var bumps = Resources.Load<Texture2D>($"Models/{name}_Normal");
        m = new Material(Resources.Load<Material>(glow > 0 ? "Glow" : bumps != null ? "Bumpy" : "Lit"));
        m.SetTexture("_BaseMap", picture);
        if (glow > 0)
        {
            m.SetTexture("_EmissionMap", picture);
            m.SetColor("_EmissionColor", Color.white * glow);
        }
        else if (bumps != null) m.SetTexture("_BumpMap", bumps);
        return skins[(name, glow)] = m;
    }

    Transform Model(string name, Transform parent, Vector3 at, float size = 1, float turn = 0, float glow = 0)
    {
        var holder = new GameObject(name).transform;
        holder.SetParent(parent, false);
        holder.localPosition = at;
        holder.localEulerAngles = new Vector3(0, turn, 0);
        holder.localScale = Vector3.one * size;
        var model = Instantiate(Resources.Load<GameObject>("Models/" + name), holder, false);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => Skin(m.name, glow)).ToArray();
        return holder;
    }

    void BuildWorld()
    {
        var world = new GameObject("World").transform;
        float a = Rules.Arena;
        Ground("Meadow", world, new Vector3(0, -0.8f, 0), new Vector3(90, 1, 90));
        Ground("Paving", world, new Vector3(0, -0.5f, 0), new Vector3(a * 2, 1, a * 2));

        for (int side = 0; side < 4; side++)
        {
            var wall = new GameObject("Wall").transform;
            wall.SetParent(world, false);
            wall.localEulerAngles = new Vector3(0, side * 90, 0);
            for (int i = 0; i < 4; i++) Model("Wall", wall, new Vector3(-7.5f + i * 5, -0.05f, a + 0.4f), 1, i % 2 * 180);
            Model("Post", wall, new Vector3(a + 0.4f, -0.1f, a + 0.4f));
            Model("Flame", wall, new Vector3(a + 0.4f, 1.97f, a + 0.4f), 1.1f, 0, 2.2f);
            var lamp = new GameObject("Lantern").AddComponent<Light>();
            lamp.transform.SetParent(wall, false);
            lamp.transform.localPosition = new Vector3(a - 0.6f, 2.6f, a - 0.6f);
            lamp.color = Palette.Lantern;
            lamp.range = 10;
            lamp.intensity = 18;
        }
        Random.InitState(7);
        for (int i = 0; i < 46; i++)
            Around(i % 3 == 0 ? "PineB" : "PineA", world, i / 46f, 16.5f, 25, 0.85f, 1.25f);
        for (int i = 0; i < 16; i++) Around("Rock", world, Random.value, 15.5f, 21, 0.6f, 1.4f);
        for (int i = 0; i < 14; i++) Around("Mushroom", world, Random.value, 15, 18, 0.9f, 1.6f, 0.45f);
        for (int i = 0; i < 120; i++)
            foreach (var r in Around("Grass", world, Random.value, 15, 21, 0.9f, 1.6f).GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = ShadowCastingMode.Off;
    }

    void Ground(string name, Transform parent, Vector3 at, Vector3 size)
    {
        var skin = new Material(Skin(name));
        skin.SetTextureScale("_BaseMap", new Vector2(size.x, size.z) / 5);     // one picture covers five metres
        Part(PrimitiveType.Cube, parent, at, size, Color.white).GetComponent<Renderer>().sharedMaterial = skin;
    }

    // Puts a thing on the meadow ring outside the walls; part goes 0..1 around it.
    Transform Around(string name, Transform parent, float part, float near, float far, float small, float big, float glow = 0)
    {
        float angle = part * Mathf.PI * 2 + Random.Range(-0.05f, 0.05f), away = Random.Range(near, far);
        return Model(name, parent, new Vector3(Mathf.Cos(angle) * away, -0.32f, Mathf.Sin(angle) * away), Random.Range(small, big), Random.Range(0, 360), glow);
    }

    // A fox courier from Blender: one mesh, 27 bones, three clips (Idle, Run, Win).
    const float FoxSize = 1f;
    void BuildHero()
    {
        hero = new GameObject("Hero").transform;
        body = Model("Fox", hero, Vector3.zero, FoxSize);
        clips = body.GetComponentInChildren<Animation>();
        var lamp = new GameObject("FoxLight").AddComponent<Light>();     // a small warm light keeps the fox easy to find
        lamp.transform.SetParent(hero, false);
        lamp.transform.localPosition = new Vector3(0, 2.6f, 0);
        lamp.color = Palette.HeroLight;
        lamp.range = 6;
        lamp.intensity = 7;
        foreach (AnimationState s in clips)
        {
            s.wrapMode = WrapMode.Loop;
            clipNames[s.name.Split('|').Last()] = s.name;
        }
        clips.Play(clipNames["Idle"]);
    }

    // Everything that changes from level to level.
    void BuildThings()
    {
        if (things != null) Destroy(things.gameObject);
        things = new GameObject("Things").transform;
        crystals.Clear();
        balls.Clear();
        hunters.Clear();
        thorns.Clear();
        moon.color = level.Moon;
        foreach (var rock in level.Rocks)
            foreach (var r in Model("Rock", things, new Vector3(rock.X, -0.08f, rock.Z), rock.Size * 1.35f, rock.X * 40 + rock.Z * 70).GetComponentsInChildren<Renderer>())
                r.material.SetColor("_BaseColor", new Color(1.7f, 1.5f, 1.25f));       // paler and warmer than the floor, so it reads as an obstacle
        foreach (var trap in level.Traps)
        {
            Model("Plate", things, new Vector3(trap.X, 0, trap.Z));
            thorns.Add(Model("Thorns", things, new Vector3(trap.X, -0.75f, trap.Z), 1, 0, 0.12f));
        }
        foreach (var at in level.Crystals)
        {
            var c = new GameObject("Crystal").transform;
            c.SetParent(things, false);
            c.position = at;
            Model("Crystal", c, Vector3.up * 0.4f, 1, 0, 0.5f);
            if (!level.Traps.Any(t => Flat(new Vector3(t.X, 0, t.Z) - at) < 1))      // a disc would hide the thorns
                Part(PrimitiveType.Cylinder, c, Vector3.up * 0.02f, new Vector3(1.1f, 0.01f, 1.1f), Color.Lerp(Palette.Floor, Palette.Accent, 0.35f));
            crystals.Add(c);
        }
        foreach (var ball in level.Balls) balls.Add(NewBall("Spiker", ball.Start, 0.18f));
        foreach (var at in level.Hunters) hunters.Add(NewBall("Hunter", at, 0.45f));
        ways = level.Balls.Select(b => b.Way).ToArray();
    }

    Transform NewBall(string model, Vector3 at, float glow)
    {
        var b = new GameObject(model).transform;
        b.SetParent(things, false);
        b.position = at + Vector3.up * 0.75f;
        Model(model, b, Vector3.zero, 1, 0, glow);
        return b;
    }

    void BuildLight()
    {
        moon = new GameObject("Moon").AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.intensity = 1.0f;
        moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(50, -35, 0);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Palette.Wall;
        RenderSettings.ambientEquatorColor = Palette.Floor;
        RenderSettings.ambientGroundColor = new Color(0.16f, 0.12f, 0.12f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Palette.Night;
        RenderSettings.skybox = Resources.Load<Material>("Sky");
        RenderSettings.fogStartDistance = 24;
        RenderSettings.fogEndDistance = 46;
        new GameObject("Look").AddComponent<Volume>().sharedProfile = Resources.Load<VolumeProfile>("LookB");
    }

    void BuildCamera()
    {
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.gameObject.AddComponent<AudioListener>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var brain = cam.gameObject.AddComponent<CinemachineBrain>();
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.1f);

        orbit = new GameObject("Orbit").transform;
        titleCam = new GameObject("TitleCam").AddComponent<CinemachineCamera>();
        titleCam.transform.SetParent(orbit, false);
        titleCam.transform.localPosition = new Vector3(1.2f, 2.6f, -6.5f);
        titleCam.transform.localEulerAngles = new Vector3(9, 0, 0);
        titleCam.Lens.FieldOfView = 50;

        playCam = new GameObject("PlayCam").AddComponent<CinemachineCamera>();
        playCam.transform.rotation = Quaternion.Euler(54, 0, 0);
        playCam.Lens.FieldOfView = 58;
        playCam.Follow = hero;
        var follow = playCam.gameObject.AddComponent<CinemachineFollow>();
        follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
        follow.TrackerSettings.PositionDamping = Vector3.one * 0.6f;
        follow.FollowOffset = new Vector3(0, 12.5f, -8.4f);
        // In a built game these components start with zeros, so every value is set by hand.
        var ear = playCam.gameObject.AddComponent<CinemachineImpulseListener>();
        ear.ApplyAfter = CinemachineCore.Stage.Aim;
        ear.ChannelMask = 1;
        ear.Gain = 1;
        shake = gameObject.AddComponent<CinemachineImpulseSource>();
        shake.ImpulseDefinition = new CinemachineImpulseDefinition
        {
            ImpulseChannel = 1,
            ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump,
            ImpulseDuration = 0.22f,
            ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform,
            DissipationDistance = 100,
            PropagationSpeed = 343,
        };
        shake.DefaultVelocity = new Vector3(0.35f, -0.5f, 0);
    }

    static ParticleSystem Particles(string name, int max)
    {
        var p = new GameObject(name).AddComponent<ParticleSystem>();
        p.Stop();
        var main = p.main;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        var dot = new Texture2D(32, 32);
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 32; y++)
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1 - new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f) * 2)));
        dot.Apply();
        var round = new Material(Resources.Load<Material>("Spark"));
        round.SetTexture("_BaseMap", dot);
        p.GetComponent<ParticleSystemRenderer>().sharedMaterial = round;
        return p;
    }

    // One particle system for every burst, one for the glowing dust in the air.
    void BuildEffects()
    {
        sparks = Particles("Sparks", 300);
        var main = sparks.main;
        main.gravityModifier = 0.8f;
        var emission = sparks.emission;
        emission.enabled = false;
        var shrink = sparks.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
        sparks.Play();

        var motes = Particles("Motes", 24);
        var mm = motes.main;
        mm.loop = true;
        mm.startLifetime = 8;
        mm.startSpeed = 0.25f;
        mm.startSize = 0.09f;
        mm.startColor = Alpha(Palette.Accent, 0.55f);
        mm.prewarm = true;
        var rate = motes.emission;
        rate.rateOverTime = 3;
        var box = motes.shape;
        box.shapeType = ParticleSystemShapeType.Box;
        box.scale = new Vector3(20, 3, 20);
        motes.transform.position = new Vector3(0, 2.2f, 0);
        motes.Play();
    }

    void Burst(Vector3 at, int count, float speed, float size, float life, params Color[] colors)
    {
        for (int i = 0; i < count; i++)
        {
            var way = Random.onUnitSphere;
            way.y = Mathf.Abs(way.y) + 0.3f;
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = at,
                velocity = way * speed * Random.Range(0.6f, 1.2f),
                startSize = size * Random.Range(0.7f, 1.2f),
                startLifetime = life * Random.Range(0.7f, 1.1f),
                startColor = colors[i % colors.Length],
            }, 1);
        }
    }
}
