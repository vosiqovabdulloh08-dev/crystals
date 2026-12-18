using UnityEngine;

// Numbers of the game. Change them here: nothing else needs to be touched.
public static class Rules
{
    public const float Arena = 10f;                 // half of the yard, in metres
    public const float Speed = 7f;                  // fox, metres per second
    public const float DashSpeed = 21f, DashTime = 0.17f, DashPause = 1.2f;
    public const float PickRadius = 1.1f, HitRadius = 1.15f, TrapRadius = 1.1f;
    public const float SafeAfterHit = 1.5f;         // seconds without damage after a hit
    public const int Lives = 3;

    // Thorns: hidden, then they peek out as a warning, then they strike. 0 = hidden, 1 = fully out.
    public const float TrapCycle = 2.6f;
    public static float Thorns(Trap trap, float clock)
    {
        float t = Mathf.Repeat(clock + trap.Delay, TrapCycle);
        if (t < 1.3f) return 0;
        if (t < 1.8f) return 0.25f;
        return t < 2.5f ? 1 : 0;
    }

    // Moves a ball, bounces it off the walls and the rocks.
    public static Vector3 Roll(Vector3 at, ref Vector3 way, float speed, Rock[] rocks, float dt)
    {
        at += way.normalized * speed * dt;
        float edge = Arena - 0.7f;
        if (Mathf.Abs(at.x) > edge) { way.x = -Mathf.Sign(at.x) * Mathf.Abs(way.x); at.x = Mathf.Sign(at.x) * edge; }
        if (Mathf.Abs(at.z) > edge) { way.z = -Mathf.Sign(at.z) * Mathf.Abs(way.z); at.z = Mathf.Sign(at.z) * edge; }
        foreach (var rock in rocks)
        {
            var off = new Vector3(at.x - rock.X, 0, at.z - rock.Z);
            float reach = rock.Size + 0.6f;
            if (off.magnitude >= reach) continue;
            var out_ = off.normalized;
            if (Vector3.Dot(way, out_) < 0) way = Vector3.Reflect(way, out_);
            at = new Vector3(rock.X + out_.x * reach, at.y, rock.Z + out_.z * reach);
        }
        return at;
    }

    // Keeps a walker inside the walls and outside the rocks.
    public static Vector3 Clamp(Vector3 at, Rock[] rocks)
    {
        foreach (var rock in rocks)
        {
            var off = new Vector3(at.x - rock.X, 0, at.z - rock.Z);
            float reach = rock.Size + 0.5f;
            if (off.magnitude < reach) at = new Vector3(rock.X, at.y, rock.Z) + off.normalized * reach;
        }
        float edge = Arena - 0.5f;
        return new Vector3(Mathf.Clamp(at.x, -edge, edge), at.y, Mathf.Clamp(at.z, -edge, edge));
    }
}

public readonly struct Rock
{
    public readonly float X, Z, Size;
    public Rock(float x, float z, float size) { X = x; Z = z; Size = size; }
}

public readonly struct Trap
{
    public readonly float X, Z, Delay;
    public Trap(float x, float z, float delay) { X = x; Z = z; Delay = delay; }
}

public readonly struct Ball
{
    public readonly Vector3 Start, Way;
    public Ball(float x, float z, float wayX, float wayZ) { Start = new Vector3(x, 0, z); Way = new Vector3(wayX, 0, wayZ); }
}

public class Level
{
    public string Name, Hint;
    public float Seconds;                           // time limit
    public float StarSeconds;                       // win faster than this for the second star
    public float BallSpeed;
    public float HunterSpeed = 3.4f;
    public Color Moon = new(0.81f, 0.90f, 1f);
    public Ball[] Balls = { };
    public Vector3[] Hunters = { };                 // violet balls that follow the fox
    public Rock[] Rocks = { };
    public Trap[] Traps = { };
    public Vector3[] Crystals;                      // always 12; x is right, z is away from the camera

    public static readonly Level[] All =
    {
        new()
        {
            Name = "ТИХИЙ ДВОР", Hint = "WASD: БЕГАТЬ      ПРОБЕЛ: РЫВОК СКВОЗЬ ШАРЫ",
            Seconds = 60, StarSeconds = 15, BallSpeed = 4.5f,
            Balls = new Ball[] { new(-6, 6.5f, 0.8f, -0.6f), new(6, 2, -0.6f, 0.8f) },
            Crystals = new Vector3[]
            {
                new(-8, 0, 8), new(0, 0, 8.5f), new(8, 0, 7), new(-4, 0, 5), new(4.5f, 0, 4), new(-8.5f, 0, 1),
                new(8.5f, 0, -1), new(-5, 0, -4), new(3, 0, -3.5f), new(-8, 0, -8), new(1, 0, -8.5f), new(8, 0, -7.5f),
            },
        },
        new()
        {
            Name = "КАМНИ", Hint = "КАМНИ ОСТАНАВЛИВАЮТ И ТЕБЯ, И ШАРЫ",
            Seconds = 50, StarSeconds = 17, BallSpeed = 5,
            Balls = new Ball[] { new(-6, 6.5f, 0.8f, -0.6f), new(6, 2, -0.6f, 0.8f), new(-3, -7.5f, 0.9f, 0.45f) },
            Rocks = new Rock[] { new(-4, 2, 1.2f), new(4, -1.5f, 1.2f), new(0, 5.5f, 1.1f), new(-1.5f, -5.5f, 1.1f), new(6.5f, 6, 1.1f) },
            Crystals = new Vector3[]
            {
                new(-8, 0, 8), new(0, 0, 8.4f), new(8.6f, 0, 3), new(-4, 0, 5), new(3, 0, 3), new(-8.5f, 0, 1),
                new(8, 0, -1.5f), new(-5, 0, -3), new(1.5f, 0, -1.5f), new(-8, 0, -8), new(1, 0, -8.5f), new(8, 0, -7.5f),
            },
        },
        new()
        {
            Name = "ШИПЫ", Hint = "ШИПЫ ВЫЛЕЗАЮТ ИЗ ПЛИТ. СМОТРИ НА НИХ И ЖДИ",
            Seconds = 50, StarSeconds = 20, BallSpeed = 5, Moon = new(0.75f, 1f, 0.88f),
            Balls = new Ball[] { new(-7, 3, 0.7f, 0.7f), new(7, -3, -0.8f, 0.5f), new(2, -8.5f, 0.9f, 0.4f) },
            Rocks = new Rock[] { new(-3.5f, 0, 1.1f), new(3.5f, 0, 1.1f) },
            Traps = new Trap[] { new(-5, 5, 0), new(5, 5, 0.6f), new(-5, -5, 1.2f), new(5, -5, 1.8f), new(0, 7, 0.9f), new(0, -6, 2.2f) },
            Crystals = new Vector3[]
            {
                new(-5, 0, 5), new(5, 0, 5), new(-5, 0, -5), new(5, 0, -5), new(0, 0, 7), new(0, 0, -6),
                new(-8.5f, 0, 0), new(8.5f, 0, 0), new(-8.5f, 0, 8.5f), new(8.5f, 0, 8.5f), new(8.5f, 0, -8.5f), new(-8.5f, 0, -8.5f),
            },
        },
        new()
        {
            Name = "ОХОТНИК", Hint = "ФИОЛЕТОВЫЙ ШАР ИДЁТ ЗА ТОБОЙ. НЕ СТОЙ НА МЕСТЕ",
            Seconds = 45, StarSeconds = 20, BallSpeed = 5.5f, Moon = new(0.86f, 0.80f, 1f),
            Balls = new Ball[] { new(-7, 7.5f, 0.6f, -0.8f), new(7, -6.5f, -0.7f, 0.7f) },
            Hunters = new Vector3[] { new(0, 0, 8.5f) },
            Rocks = new Rock[] { new(-4.5f, 4, 1.3f), new(4.5f, 4, 1.3f), new(-4.5f, -4, 1.3f), new(4.5f, -4, 1.3f) },
            Crystals = new Vector3[]
            {
                new(0, 0, 5), new(0, 0, -5), new(-7.5f, 0, 0), new(7.5f, 0, 0), new(-8.5f, 0, 8), new(8.5f, 0, 8),
                new(-8.5f, 0, -8), new(8.5f, 0, -8), new(-2.5f, 0, 8), new(2.5f, 0, -8), new(-3, 0, 0), new(3, 0, 0),
            },
        },
        new()
        {
            Name = "ПОЛНОЛУНИЕ", Hint = "ВСЁ СРАЗУ. УДАЧИ!",
            Seconds = 45, StarSeconds = 26, BallSpeed = 5.8f, HunterSpeed = 3.6f, Moon = new(1f, 0.82f, 0.74f),
            Balls = new Ball[] { new(-8, 2, 0.7f, 0.7f), new(8, -1, -0.8f, 0.6f), new(6.5f, 7.5f, -0.6f, -0.8f), new(-6.5f, -7, 0.9f, 0.4f) },
            Hunters = new Vector3[] { new(0, 0, -8.8f) },
            Rocks = new Rock[] { new(0, 4.5f, 1.2f), new(-5, -2.5f, 1.2f), new(5, -2.5f, 1.2f) },
            Traps = new Trap[] { new(-5, 5, 0), new(5, 5, 1.3f), new(0, -5, 0.6f), new(0, 8, 1.9f) },
            Crystals = new Vector3[]
            {
                new(-5, 0, 5), new(5, 0, 5), new(0, 0, -5), new(0, 0, 8), new(-8.5f, 0, 8.5f), new(8.5f, 0, 8.5f),
                new(-8.5f, 0, -1), new(8.5f, 0, 1.5f), new(-8, 0, -8), new(8, 0, -8), new(-2.7f, 0, 0.5f), new(2.7f, 0, 0.5f),
            },
        },
    };
}
