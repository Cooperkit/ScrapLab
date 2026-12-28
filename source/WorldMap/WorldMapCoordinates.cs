using System;

namespace ScrapLab.WorldMap
{
    internal static class WorldMapCoordinates
    {
        internal static readonly double WorldMinX =
            WorldMapContract.OverworldCellMinX * WorldMapContract.CellSize;
        internal static readonly double WorldMaxXExclusive =
            (WorldMapContract.OverworldCellMaxX + 1) *
            WorldMapContract.CellSize;
        internal static readonly double WorldMinY =
            WorldMapContract.OverworldCellMinY * WorldMapContract.CellSize;
        internal static readonly double WorldMaxYExclusive =
            (WorldMapContract.OverworldCellMaxY + 1) *
            WorldMapContract.CellSize;

        internal static int WorldToCell(double coordinate)
        {
            RequireFinite(coordinate, "coordinate");
            return checked((int)Math.Floor(
                coordinate / WorldMapContract.CellSize));
        }

        internal static MapVector3 WorldToMap(
            double worldX, double worldY, double worldZ)
        {
            RequireFinite(worldX, "worldX");
            RequireFinite(worldY, "worldY");
            RequireFinite(worldZ, "worldZ");
            return new MapVector3
            {
                X = worldX - WorldMinX,
                Y = WorldMaxYExclusive - worldY,
                Z = worldZ
            };
        }

        internal static MapVector3 MapToWorld(
            double mapX, double mapY, double mapZ)
        {
            RequireFinite(mapX, "mapX");
            RequireFinite(mapY, "mapY");
            RequireFinite(mapZ, "mapZ");
            return new MapVector3
            {
                X = mapX + WorldMinX,
                Y = WorldMaxYExclusive - mapY,
                Z = mapZ
            };
        }

        internal static MapVector3 WorldToThree(
            double worldX, double worldY, double worldZ)
        {
            RequireFinite(worldX, "worldX");
            RequireFinite(worldY, "worldY");
            RequireFinite(worldZ, "worldZ");
            // Scrap Mechanic is Z-up. Three.js is Y-up. Negating world Y
            // keeps north at the top of the north-up camera.
            return new MapVector3
            {
                X = worldX,
                Y = worldZ,
                Z = -worldY
            };
        }

        internal static MapVector3 ThreeToWorld(
            double sceneX, double sceneY, double sceneZ)
        {
            RequireFinite(sceneX, "sceneX");
            RequireFinite(sceneY, "sceneY");
            RequireFinite(sceneZ, "sceneZ");
            return new MapVector3
            {
                X = sceneX,
                Y = -sceneZ,
                Z = sceneY
            };
        }

        internal static bool IsInsideOverworld(double worldX, double worldY)
        {
            return worldX >= WorldMinX && worldX < WorldMaxXExclusive &&
                worldY >= WorldMinY && worldY < WorldMaxYExclusive;
        }

        internal static MapVector3 CellCenter(int cellX, int cellY, double z)
        {
            if (cellX < WorldMapContract.OverworldCellMinX ||
                cellX > WorldMapContract.OverworldCellMaxX)
                throw new ArgumentOutOfRangeException("cellX");
            if (cellY < WorldMapContract.OverworldCellMinY ||
                cellY > WorldMapContract.OverworldCellMaxY)
                throw new ArgumentOutOfRangeException("cellY");
            RequireFinite(z, "z");
            return new MapVector3
            {
                X = (cellX + 0.5) * WorldMapContract.CellSize,
                Y = (cellY + 0.5) * WorldMapContract.CellSize,
                Z = z
            };
        }

        private static void RequireFinite(double value, string name)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(
                    name, "Map coordinates must be finite.");
        }
    }
}
