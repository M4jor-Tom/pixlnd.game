using Godot;

namespace Pixlnd.Game.World;

internal static class VoxelMesher
{
    private static readonly (int X, int Y, int Z)[] Neighbours = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    internal static ArrayMesh Columns(int x0, int z0, int width, int depth, float minimum, Func<double, double, double> height, Func<double, double, string> color)
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var heights = new float[width + 2, depth + 2];
        for (var dx = 0; dx < width + 2; dx++)
            for (var dz = 0; dz < depth + 2; dz++) heights[dx, dz] = (float)height(x0 + dx - 1, z0 + dz - 1);
        for (var x = x0; x < x0 + width; x++)
            for (var z = z0; z < z0 + depth; z++)
            {
                var y = heights[x - x0 + 1, z - z0 + 1];
                var c = new Color(color(x, z));
                var lx = x - x0; var lz = z - z0;
                Quad(surface, new(lx, y, lz), new(lx + 1, y, lz), new(lx + 1, y, lz + 1), new(lx, y, lz + 1), Vector3.Up, c);
                if (y > minimum) Quad(surface, new(lx, minimum, lz + 1), new(lx + 1, minimum, lz + 1), new(lx + 1, minimum, lz), new(lx, minimum, lz), Vector3.Down, c.Darkened(0.4f));
                foreach (var (dx, _, dz) in Neighbours.Where(n => n.Y == 0))
                {
                    var lower = heights[lx + dx + 1, lz + dz + 1];
                    if (lower >= y) continue;
                    var shade = c.Darkened(0.18f);
                    if (dx == 1) Quad(surface, new(lx + 1, lower, lz), new(lx + 1, lower, lz + 1), new(lx + 1, y, lz + 1), new(lx + 1, y, lz), Vector3.Right, shade);
                    if (dx == -1) Quad(surface, new(lx, lower, lz + 1), new(lx, lower, lz), new(lx, y, lz), new(lx, y, lz + 1), Vector3.Left, shade);
                    if (dz == 1) Quad(surface, new(lx + 1, lower, lz + 1), new(lx, lower, lz + 1), new(lx, y, lz + 1), new(lx + 1, y, lz + 1), Vector3.Back, shade);
                    if (dz == -1) Quad(surface, new(lx, lower, lz), new(lx + 1, lower, lz), new(lx + 1, y, lz), new(lx, y, lz), Vector3.Forward, shade);
                }
            }
        surface.Index();
        return surface.Commit();
    }

    private static void Quad(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color)
    {
        foreach (var vertex in new[] { a, b, c, a, c, d })
        {
            surface.SetNormal(normal); surface.SetColor(color); surface.AddVertex(vertex);
        }
    }
}
