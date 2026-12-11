using UnityEngine;
using Wayfarer.Battle;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// A battle right where it happens: the patch of the world's map round the hero and the foes
    /// becomes the board. Its cells are the world's cells (2 x 2 tiles), so they line up with the
    /// map; a cell any of whose tiles can't be walked (a tree, a fence, water, a house, a bench)
    /// is occupied, and Python keeps the units off it. The board is longer along the line from
    /// the hero to the foes; each side gathers a little apart from the middle on its own side.
    /// Nothing here is about one map: it is all read off the world file.
    public static class MapBattle
    {
        public const int Long = 14, Short = 9;   // cells
        const float Apart = 0.3f;                // each side's point from the middle, of the board's length

        public static Encounter.MapBoard Around(WorldView view, Vector3 hero, Vector3 foes)
        {
            var w = view.World;
            var d = new Vector2(foes.x - hero.x, hero.z - foes.z);   // in tiles: x east, y south
            if (d.sqrMagnitude < 1e-4f) d = Vector2.right;
            bool alongX = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
            int cw = alongX ? Long : Short, ch = alongX ? Short : Long;

            // the middle in tiles, the board's corner on an even tile (a world cell's corner), on the map
            var mid = (hero + foes) / 2f;
            float mx = mid.x, my = w.Height - mid.z;
            int tx0 = Mathf.Clamp(2 * Mathf.RoundToInt((mx - cw) / 2f), 0, Mathf.Max(0, w.Width - 2 * cw) & ~1);
            int ty0 = Mathf.Clamp(2 * Mathf.RoundToInt((my - ch) / 2f), 0, Mathf.Max(0, w.Height - 2 * ch) & ~1);

            var board = new Encounter.MapBoard
            {
                Width = cw, Height = ch, Cell = 2f, Origin = new Vector2(tx0, w.Height - ty0), Ground = view.GroundAt,
            };
            for (int cy = 0; cy < ch; cy++)
            for (int cx = 0; cx < cw; cx++)
            {
                bool free = true;
                for (int j = 0; j < 2 && free; j++)
                for (int i = 0; i < 2 && free; i++)
                {
                    int tx = tx0 + 2 * cx + i, ty = ty0 + 2 * cy + j;
                    free = w.IsWalkable(tx, ty) && w.RegionAt(tx, ty) != WorldData.Wall;
                }
                if (!free) board.Occupied.Add(new Vector2Int(cx, cy));
            }

            // each side's point: from the middle, toward where it came from
            var dir = d.normalized;
            var centre = new Vector2(cw / 2f, ch / 2f);
            float reach = Apart * (alongX ? cw : ch);
            board.Heroes = Cell(centre - dir * reach, cw, ch);
            board.Enemies = Cell(centre + dir * reach, cw, ch);
            return board;
        }

        static Vector2Int Cell(Vector2 p, int w, int h) =>
            new(Mathf.Clamp(Mathf.FloorToInt(p.x), 0, w - 1), Mathf.Clamp(Mathf.FloorToInt(p.y), 0, h - 1));
    }
}
