using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace LevelGeneration
{
    /// <summary>
    /// Singleton: the level's water as a flat grid of CellSize cells over the whole level, from Origin (world x, z), for the
    /// elements' effects on water (WaterElementSystems). Each cell is a WaterCell in the same entity's buffer, row by row.
    /// Made by LevelWater.Build from the solved terrain, so every machine has the same grid.
    /// </summary>
    public struct WaterGrid : IComponentData
    {
        public float2 Origin;
        public float CellSize;
        public int Width, Height;
        public int Bodies;      // How many separate bodies of water (Body 0 .. Bodies - 1)

        /// <summary>The cell under a world position, or -1 outside the grid.</summary>
        public int CellAt(float3 position)
        {
            int2 cell = (int2)math.floor((position.xz - Origin) / CellSize);
            if (cell.x < 0 || cell.y < 0 || cell.x >= Width || cell.y >= Height) return -1;
            return cell.x + cell.y * Width;
        }

        /// <summary>A cell's middle at height y.</summary>
        public float3 CellCenter(int index, float y) =>
            new float3(Origin.x + (index % Width + 0.5f) * CellSize, y, Origin.y + (index / Width + 0.5f) * CellSize);
    }

    /// <summary>One cell of the WaterGrid: whether it's water (and which body), and what the elements are doing to it.</summary>
    public struct WaterCell : IBufferElementData
    {
        public int Body;            // -1: dry. Bridges count as water: it runs on under them
        public float GroundY;       // The level's ground height here (from the bent grid), for colliders until SurfaceY is known
        public float SurfaceY;      // The water's surface, found the first time it's needed (NaN until then)

        // Cold: chill stacks like a unit's (Chilled); at max stacks it freezes for Frozen seconds
        public int Chill;
        public float ChillTime;
        public float Frozen;
        public Entity Ice;          // The ice collider while frozen (WaterIceSystem)

        // Poison: infected, by InfectedBy (whose poison it is; may be gone). It grows and clears at the patch's edges (WaterBody)
        public bool Infected;
        public Entity InfectedBy;

        // Lightning: seconds left of the flash across the body (only shown)
        public float Shock;

        public bool IsWater => Body >= 0;
    }

    /// <summary>
    /// One body of water (WaterCell.Body indexes the WaterGrid entity's buffer of these). Mood (0 to 1) leans its poison
    /// toward spreading (high) or clearing (low); it wanders at random while the body is poisoned (WaterCellSystem).
    /// </summary>
    public struct WaterBody : IBufferElementData
    {
        public float Mood;
    }

    /// <summary>Builds the WaterGrid from the solved level.</summary>
    public static class LevelWater
    {
        public const float CellSize = 1f;

        /// <param name="terrain">Per corner of the level (width + 1 by height + 1), a WfcTerrain</param>
        /// <param name="toWorld">A level grid position (corners, x east and y north) to the world, on the bent ground</param>
        public static void Build(EntityManager entityManager, int width, int height, byte[] terrain, System.Func<float, float, float3> toWorld)
        {
            using (var old = entityManager.CreateEntityQuery(ComponentType.ReadOnly<WaterGrid>()))
                entityManager.DestroyEntity(old);

            int cw = width + 1, ch = height + 1;
            bool Liquid(int x, int y) => x >= 0 && y >= 0 && x < cw && y < ch && terrain[x + y * cw] == (byte)WfcTerrain.Water;
            // As LevelFlow: a crossing (dry with water on both sides, a bridge) carries the water on under it
            var wet = new float[cw * ch];
            var corners = new float3[cw * ch];
            float3 min = new float3(float.MaxValue), max = new float3(float.MinValue);
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    int i = x + y * cw;
                    wet[i] = Liquid(x, y) || (Liquid(x - 1, y) && Liquid(x + 1, y)) || (Liquid(x, y - 1) && Liquid(x, y + 1)) ? 1f : 0f;
                    corners[i] = toWorld(x, y);
                    min = math.min(min, corners[i]);
                    max = math.max(max, corners[i]);
                }

            var grid = new WaterGrid
            {
                Origin = math.floor(min.xz),
                CellSize = CellSize,
                Width = (int)math.ceil((max.x - math.floor(min.x)) / CellSize) + 1,
                Height = (int)math.ceil((max.z - math.floor(min.z)) / CellSize) + 1,
            };
            var cells = new WaterCell[grid.Width * grid.Height];
            for (int i = 0; i < cells.Length; i++) cells[i] = new WaterCell { Body = -1, SurfaceY = float.NaN };

            // Each level cell's bent quad, as two triangles: every grid cell whose middle falls inside takes the corners'
            // wetness there (more than half wet is water) and the ground's height
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int a = x + y * cw, b = a + 1, c = a + cw, d = c + 1;     // SW, SE, NW, NE
                    if (wet[a] + wet[b] + wet[c] + wet[d] == 0f) continue;
                    Rasterize(grid, cells, corners[a], corners[b], corners[d], new float2(0, 0), new float2(1, 0), new float2(1, 1), wet[a], wet[b], wet[c], wet[d]);
                    Rasterize(grid, cells, corners[a], corners[d], corners[c], new float2(0, 0), new float2(1, 1), new float2(0, 1), wet[a], wet[b], wet[c], wet[d]);
                }

            grid.Bodies = FindBodies(grid, cells);
            var entity = entityManager.CreateEntity(typeof(WaterGrid));
            entityManager.SetName(entity, "WaterGrid");
            entityManager.SetComponentData(entity, grid);
            var buffer = entityManager.AddBuffer<WaterCell>(entity);
            buffer.CopyFrom(new NativeArray<WaterCell>(cells, Allocator.Temp));
            entityManager.AddBuffer<WaterChanged>(entity);   // Cells the host changed, for the clients (WaterSyncSendSystem)
            entityManager.AddBuffer<WaterBody>(entity).Resize(grid.Bodies, NativeArrayOptions.ClearMemory);
        }

        static void Rasterize(WaterGrid grid, WaterCell[] cells, float3 p0, float3 p1, float3 p2, float2 uv0, float2 uv1, float2 uv2,
                              float wetSW, float wetSE, float wetNW, float wetNE)
        {
            float2 lo = math.min(math.min(p0.xz, p1.xz), p2.xz), hi = math.max(math.max(p0.xz, p1.xz), p2.xz);
            int2 from = (int2)math.floor((lo - grid.Origin) / grid.CellSize), to = (int2)math.floor((hi - grid.Origin) / grid.CellSize);
            float2 e0 = p1.xz - p0.xz, e1 = p2.xz - p0.xz;
            float area = e0.x * e1.y - e0.y * e1.x;
            if (math.abs(area) < 1e-6f) return;
            for (int cy = math.max(0, from.y); cy <= math.min(grid.Height - 1, to.y); cy++)
                for (int cx = math.max(0, from.x); cx <= math.min(grid.Width - 1, to.x); cx++)
                {
                    float2 p = grid.Origin + (new float2(cx, cy) + 0.5f) * grid.CellSize - p0.xz;
                    float w1 = (p.x * e1.y - p.y * e1.x) / area, w2 = (e0.x * p.y - e0.y * p.x) / area, w0 = 1f - w1 - w2;
                    if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                    float2 uv = w0 * uv0 + w1 * uv1 + w2 * uv2;
                    float wetness = math.lerp(math.lerp(wetSW, wetSE, uv.x), math.lerp(wetNW, wetNE, uv.x), uv.y);
                    int index = cx + cy * grid.Width;
                    cells[index].GroundY = w0 * p0.y + w1 * p1.y + w2 * p2.y;
                    if (wetness > 0.5f) cells[index].Body = int.MaxValue;   // Water; its body is found next
                }
        }

        // Numbers each body of touching water cells (four neighbours); returns how many there are
        static int FindBodies(WaterGrid grid, WaterCell[] cells)
        {
            int bodies = 0;
            var queue = new Queue<int>();
            for (int start = 0; start < cells.Length; start++)
            {
                if (cells[start].Body != int.MaxValue) continue;
                cells[start].Body = bodies;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue(), x = i % grid.Width, y = i / grid.Width;
                    if (x > 0) Visit(i - 1);
                    if (x < grid.Width - 1) Visit(i + 1);
                    if (y > 0) Visit(i - grid.Width);
                    if (y < grid.Height - 1) Visit(i + grid.Width);
                }
                bodies++;
            }
            return bodies;

            void Visit(int n)
            {
                if (cells[n].Body != int.MaxValue) return;
                cells[n].Body = bodies;
                queue.Enqueue(n);
            }
        }
    }
}
