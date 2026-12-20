using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Maps the simulation's annex grid (1 m cells) to world space behind the garage's back wall.</summary>
    public static class AnnexGrid
    {
        /// <summary>World x of cell column 0's left edge.</summary>
        public const float OriginX = -3f;
        /// <summary>World z of cell row 0's edge at the garage wall; rows grow toward -z.</summary>
        public const float OriginZ = -4.2f;
        public const float Cell = 1f;

        public static Vector3 CellCenter(int x, int z) => new Vector3(OriginX + (x + 0.5f) * Cell, 0f, OriginZ - (z + 0.5f) * Cell);

        public static bool WorldToCell(Vector3 p, out int x, out int z)
        {
            x = Mathf.FloorToInt((p.x - OriginX) / Cell);
            z = Mathf.FloorToInt((OriginZ - p.z) / Cell);
            return x >= 0 && z >= 0 && x < Balance.AnnexCellsX && z < Balance.AnnexCellsZ;
        }

        /// <summary>Center of a footprint whose minimum corner is (x, z).</summary>
        public static Vector3 FootprintCenter(int x, int z, int sx, int sz) =>
            new Vector3(OriginX + (x + sx * 0.5f) * Cell, 0f, OriginZ - (z + sz * 0.5f) * Cell);

        /// <summary>rot 0: the front faces the garage (+z).</summary>
        public static Quaternion Rotation(int rot) => Quaternion.Euler(0f, rot * 90f, 0f);
    }
}
