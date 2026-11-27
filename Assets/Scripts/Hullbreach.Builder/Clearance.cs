using System.Collections.Generic;
using Hullbreach.Core;

namespace Hullbreach.Builder
{
    // Per-type "keep this cell empty" / "must be attached here" geometry;
    // see docs/reference/hullbreach-builder.md#clearance.
    // frob:doc docs/reference/hullbreach-builder.md#clearance
    public static class Clearance
    {
        // Fills `cells` with cells that must stay empty for a block at `key`
        // and returns true; false (cells empty) for an unknown typeId or
        // out-of-range key, so empty-with-true means "needs none". An ahead
        // cell off the grid is not reserved (nothing can occupy it). See
        // docs/reference/hullbreach-builder.md#clearance for per-type rules.
        // frob:doc docs/reference/hullbreach-builder.md#clearance
        public static bool TryReservedCells(int key, byte typeId, byte modifiers, List<int> cells)
        {
            cells.Clear();
            BlockKey.Unpack(key, out int x, out int y);
            if (!BlockTypes.IsValid(typeId) || !BlockKey.InRange(x, y)) return false;

            switch (typeId)
            {
                case BlockTypes.Thruster:
                    int exhaust = Facing.Behind(key, modifiers);
                    if (exhaust != -1) cells.Add(exhaust);
                    break;

                case BlockTypes.Cannon:
                case BlockTypes.Fin:
                    {
                        int ahead = Facing.Ahead(key, modifiers);
                        if (ahead != -1) cells.Add(ahead);
                    }
                    break;

                case BlockTypes.RetroThruster:
                    Facing.Step(modifiers, out int dx, out int dy);
                    AddIfInRange(cells, x + dy, y - dx);
                    AddIfInRange(cells, x - dy, y + dx);
                    break;
            }

            return true;
        }

        // True when `typeId` needs an anchor block (only Fin); see
        // docs/reference/hullbreach-builder.md#clearance.
        // frob:doc docs/reference/hullbreach-builder.md#clearance
        public static bool RequiredAnchor(int key, byte typeId, byte modifiers, out int anchorKey)
        {
            if (typeId == BlockTypes.Fin)
            {
                anchorKey = Facing.Behind(key, modifiers);
                return true;
            }

            anchorKey = -1;
            return false;
        }

        static void AddIfInRange(List<int> cells, int x, int y)
        {
            if (BlockKey.InRange(x, y)) cells.Add(BlockKey.Pack(x, y));
        }
    }
}
