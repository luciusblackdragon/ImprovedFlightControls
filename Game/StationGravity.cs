// =====================================================================================
// Game\StationGravity.cs - the pull of gravity generator blocks, where the game gives none
// -------------------------------------------------------------------------------------
// IN PLAIN ENGLISH
//   A station's (or big ship's) gravity generator blocks only pull on a character who is
//   walking. Ships, and characters flying with the jetpack, are left alone by the game, so
//   next to a station they feel no gravity at all - and auto-level had nothing to level to.
//
//   This works out what those generator blocks WOULD pull with at a given spot, so auto-level
//   can line up with the station's "down" as you come in. It only reads; it never changes how
//   anything falls or moves.
//
// HOW
//   The game tells every generator when it starts and stops working (built and switched on,
//   or switched off / removed). This keeps a list of the working ones. Asked about a spot, it
//   takes each generator in the same world, checks the spot is inside that generator's range
//   (the same box or ball shape the game uses), and asks the game's own code what that
//   generator pulls with there. The pulls are added together.
// =====================================================================================
using Keen.Game2.Simulation.GameSystems.RangedAffectGenerators.Gravity;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Gravity;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace ImprovedFlightControls.Game;

internal static class StationGravity
{
    /// <summary>Never remember more generators than this (a guard, far above any real world).</summary>
    private const int MostGenerators = 4096;

    private static Feature _feature = null!;
    private static readonly HashSet<GravityGeneratorComponent> Working = new(ReferenceEqualityComparer.Instance);
    // A copy of the list for reading, remade only when the list changes, so the every-tick
    // read never holds the lock while it calls into the game.
    private static volatile GravityGeneratorComponent[] _snapshot = [];
    private static bool _loggedFirst, _loggedProblem, _loggedElsewhere;
    // How many times in a row each generator could not be read (only ones that failed are in here).
    private static readonly Dictionary<GravityGeneratorComponent, int> Failures = new(ReferenceEqualityComparer.Instance);
    /// <summary>A generator that fails this many times in a row is dropped from the list.</summary>
    private const int MostFailures = 30;

    /// <summary>Game\Hooks.cs: "Auto-level in station gravity".</summary>
    public static void Declare(Feature f)
    {
        _feature = f;
        // The game calls these two on a generator when it starts and when it stops working.
        f.Postfix(typeof(GravityGeneratorComponent), "CreateEffectAreaTrigger", typeof(StationGravity), nameof(StartedPostfix));
        f.Postfix(typeof(GravityGeneratorComponent), "OnStoppedWorking", typeof(StationGravity), nameof(StoppedPostfix));
    }

    private static void StartedPostfix(GravityGeneratorComponent __instance)
    {
        lock (Working)
        {
            if (Working.Count >= MostGenerators || !Working.Add(__instance))
                return;
            _snapshot = [.. Working];
        }
    }

    private static void StoppedPostfix(GravityGeneratorComponent __instance) => Forget(__instance);

    private static void Forget(GravityGeneratorComponent generator)
    {
        lock (Working)
        {
            Failures.Remove(generator);
            if (Working.Remove(generator))
                _snapshot = [.. Working];
        }
    }

    /// <summary>
    /// What the working gravity generator blocks pull with at <paramref name="position"/>
    /// (m/s², a direction and strength in the world). Zero when none reaches, or when this
    /// feature is off. <paramref name="scene"/> is the world the asker lives in: in single
    /// player the game keeps two copies of everything, and only that copy is counted.
    /// </summary>
    public static Vector3 At(Scene scene, Vector3D position)
    {
        if (_feature is not { On: true })
            return Vector3.Zero;
        Vector3 sum = Vector3.Zero;
        int here = 0, blocks = 0;
        foreach (var generator in _snapshot)
        {
            try
            {
                var entity = generator.Entity;
                if (entity.Scene != scene)
                    continue;
                here++;
                // Generator blocks only: a planet's own gravity already reaches ships.
                if (entity.TryGet<CubeBlockComponent>() is not { Grid: { } grid } block)
                    continue;
                blocks++;

                // Where the spot is, as the generator block sees it.
                WorldTransform gridTransform = grid.Entity.Data.GetWorldTransform();
                var place = block.Data.GetRelativeTransform();
                Vector3 inGrid = (Vector3)WorldTransform.TransformInv(position, gridTransform);
                Vector3 local = Vector3.Transform(inGrid - (Vector3)place.Position, Quaternion.Inverse(place.Orientation));

                // The same range shapes the game uses: a ball for "spherical", a box otherwise.
                float range = generator.AffectDistance;
                bool inside = generator.GravityShape == GravityShapeType.Spherical
                    ? local.LengthSquared() <= range * range
                    : MathF.Abs(local.X) <= range && MathF.Abs(local.Y) <= range && MathF.Abs(local.Z) <= range;
                if (!inside)
                    continue;

                Vector3 pull = generator.GetGravityAtPoint(position).GravitySum;
                if (pull.IsValid())
                    sum += pull;
            }
            catch (Exception ex)
            {
                // One bad read can happen while the world is loading or changing: skip it this
                // time. A generator that keeps failing (e.g. its world was closed) is dropped.
                bool drop;
                lock (Working)
                {
                    Failures.TryGetValue(generator, out int failed);
                    Failures[generator] = ++failed;
                    drop = failed >= MostFailures;
                }
                if (drop)
                    Forget(generator);
                if (!_loggedProblem) { _loggedProblem = true; Log.Write($"Station gravity: a generator could not be read ({ex.GetType().Name}); it is skipped, and dropped if it keeps failing."); }
            }
        }
        // Once, the first time there is anything to count: enough to tell from the log
        // whether generators are being seen at all.
        var all = _snapshot;
        if (!_loggedElsewhere && here == 0 && all.Length > 0)
        {
            _loggedElsewhere = true;
            Log.Write($"Station gravity: {all.Length} working gravity generator(s) known, but none in the world you are flying in (first look this session).");
        }
        if (!_loggedFirst && here > 0)
        {
            _loggedFirst = true;
            Log.Write($"Station gravity: {here} working gravity generator(s) in this world, {blocks} of them blocks (first look this session).");
        }
        return sum;
    }
}
