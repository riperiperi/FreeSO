using FSO.Content;
using FSO.LotView.Model;
using FSO.SimAntics.Model;
using FSO.SimAntics.NetPlay.Model;

namespace FSO.SimAntics.Marshals
{
    /// <summary>
    /// The FreeSO equivalent of FLRm and WALm, as well as a simple name substitution for the roof id.
    /// </summary>
    public class VMResourceIDMarshal : VMSerializable
    {
        public Dictionary<ushort, string> WallNamesByID = new Dictionary<ushort, string>();
        public Dictionary<ushort, string> FloorNamesByID = new Dictionary<ushort, string>();
        public string Roof = "";

        public VMResourceIDMarshal()
        {
        }

        /// <summary>
        /// Generate a resource ID map from the specified lot.
        /// </summary>
        /// <param name="vm">The target lot VM.</param>
        public VMResourceIDMarshal(VM vm)
        {
            var arch = vm.Context.Architecture;
            var content = Content.Content.Get();
            var floorids = new HashSet<ushort>();

            ushort lastPattern = 0;
            foreach (var level in arch.Floors)
            {
                for (int i = 0; i < level.Length; i++)
                {
                    ref var floor = ref level[i];
                    ushort pattern = floor.Pattern;
                    if (pattern != 0 && pattern != lastPattern)
                    {
                        floorids.Add(pattern);
                        lastPattern = pattern;
                    }
                }
            }

            var wallids = new HashSet<ushort>();
            foreach (var level in arch.Walls)
            {
                for (int i = 0; i < level.Length; i++)
                {
                    ref var wall = ref level[i];
                    WallSegments segments = wall.Segments;

                    //this can get stupid. diagonal walls can also contain floors, obviously.
                    //styles don't need remapping since they are limited to the base game ones, and custom temp wall styles are restored from objects.

                    if (segments != 0)
                    {
                        if ((segments & LotView.Model.WallSegments.AnyDiag) != 0)
                        {
                            if (wall.TopLeftPattern != 0) floorids.Add(wall.TopLeftPattern);
                            if (wall.TopLeftStyle != 0) floorids.Add(wall.TopLeftStyle);

                            if (wall.BottomLeftPattern != 0) wallids.Add(wall.BottomLeftPattern);
                            if (wall.BottomRightPattern != 0) wallids.Add(wall.BottomRightPattern);
                        }
                        else if ((segments & LotView.Model.WallSegments.AnyAdj) != 0)
                        {
                            if (wall.BottomLeftPattern != 0) wallids.Add(wall.BottomLeftPattern);
                            if (wall.BottomRightPattern != 0) wallids.Add(wall.BottomRightPattern);
                            if (wall.TopLeftPattern != 0) wallids.Add(wall.TopLeftPattern);
                            if (wall.TopRightPattern != 0) wallids.Add(wall.TopRightPattern);
                        }
                    }
                }
            }

            foreach (var x in floorids)
            {
                if (content.WorldFloors.Entries.TryGetValue(x, out FloorReference fref) && fref.FileName != "global")
                {
                    FloorNamesByID.Add(x, new string([.. fref.FileName.ToLowerInvariant().TakeWhile(y => y != '.')]));
                }
            }

            foreach (var x in wallids)
            {
                if (content.WorldWalls.Entries.TryGetValue(x, out WallReference wref) && wref.FileName != "global")
                {
                    WallNamesByID.Add(x, new string([.. wref.FileName.ToLowerInvariant().TakeWhile(y => y != '.')]));
                }
            }

            if (arch.RoofStyle < content.WorldRoofs.Count) Roof = content.WorldRoofs.IDToName((int)arch.RoofStyle);
        }

        public void Apply(VM vm)
        {
            var wallMap = BuildDict(WallNamesByID, Content.Content.Get().WorldWalls.DynamicWallFromID, vm.LoadErrors, VMLoadErrorCode.MISSING_WALL);
            var floorMap = BuildDict(FloorNamesByID, Content.Content.Get().WorldFloors.DynamicFloorFromID, vm.LoadErrors, VMLoadErrorCode.MISSING_FLOOR);

            var arch = vm.Context.Architecture;

            if (floorMap.Count > 0)
            {
                ushort lastFrom = 0;
                ushort newID = 0;

                foreach (var level in arch.Floors)
                {
                    for (int i = 0; i < level.Length; i++)
                    {
                        ref var tile = ref level[i];
                        ushort pattern = tile.Pattern;
                        if (pattern != 0)
                        {
                            if (lastFrom != pattern)
                            {
                                lastFrom = pattern;

                                if (!floorMap.TryGetValue(pattern, out newID))
                                {
                                    newID = pattern;
                                }
                            }

                            tile.Pattern = newID;
                        }
                    }
                }
            }

            if (wallMap.Count > 0 || floorMap.Count > 0)
            {
                foreach (var level in arch.Walls)
                {
                    for (int i = 0; i < level.Length; i++)
                    {
                        ref var tile = ref level[i];
                        WallSegments segments = tile.Segments;
                        ushort newID;

                        if (segments != 0)
                        {
                            if (tile.BottomLeftPattern != 0)
                            {
                                if (wallMap.TryGetValue(tile.BottomLeftPattern, out newID))
                                    tile.BottomLeftPattern = newID;
                            }
                            if (tile.BottomRightPattern != 0)
                            {
                                if (wallMap.TryGetValue(tile.BottomRightPattern, out newID))
                                    tile.BottomRightPattern = newID;
                            }
                            if ((segments & WallSegments.AnyDiag) > 0)
                            {
                                //diagonally split floors
                                if (tile.TopLeftPattern != 0)
                                {
                                    if (floorMap.TryGetValue(tile.TopLeftPattern, out newID))
                                        tile.TopLeftPattern = newID;
                                }
                                if (tile.TopLeftStyle != 0)
                                {
                                    if (floorMap.TryGetValue(tile.TopLeftStyle, out newID))
                                        tile.TopLeftStyle = newID;
                                }
                            }
                            else
                            {
                                if (tile.TopLeftPattern != 0)
                                {
                                    if (wallMap.TryGetValue(tile.TopLeftPattern, out newID))
                                        tile.TopLeftPattern = newID;
                                }
                                if (tile.TopRightPattern != 0)
                                {
                                    if (wallMap.TryGetValue(tile.TopRightPattern, out newID))
                                        tile.TopRightPattern = newID;
                                }
                            }
                        }
                    }
                }
            }

            var roofID = Content.Content.Get().WorldRoofs.NameToID(Roof);
            if (roofID < 0)
            {
                vm.LoadErrors.Add(new VMLoadError(VMLoadErrorCode.MISSING_ROOF, Roof));
                roofID = 0;
            }
            arch.RoofStyle = (uint)roofID;
            arch.SignalAllDirty();
        }

        private Dictionary<ushort, ushort> BuildDict(Dictionary<ushort, string> oldIDToName, Dictionary<string, ushort> nameToID, List<VMLoadError> errors, VMLoadErrorCode code)
        {
            var result = new Dictionary<ushort, ushort>();
            foreach (var entry in oldIDToName)
            {
                ushort newID;
                if (nameToID.TryGetValue(entry.Value, out newID))
                {
                    if (newID != entry.Key)
                    {
                        result[entry.Key] = newID;
                    }
                } else
                {
                    errors.Add(new VMLoadError(code, entry.Value));
                }
            }
            return result;
        }

        public void SerializeInto(BinaryWriter writer)
        {
            writer.Write(WallNamesByID.Count);
            foreach (var item in WallNamesByID)
            {
                writer.Write(item.Key);
                writer.Write(item.Value);
            }

            writer.Write(FloorNamesByID.Count);
            foreach (var item in FloorNamesByID)
            {
                writer.Write(item.Key);
                writer.Write(item.Value);
            }

            writer.Write(Roof);
        }

        public void Deserialize(BinaryReader reader)
        {
            var wallCount = reader.ReadInt32();
            for (int i=0; i<wallCount; i++)
            {
                var id = reader.ReadUInt16();
                var name = reader.ReadString();
                WallNamesByID[id] = name;
            }

            var floorCount = reader.ReadInt32();
            for (int i = 0; i < floorCount; i++)
            {
                var id = reader.ReadUInt16();
                var name = reader.ReadString();
                FloorNamesByID[id] = name;
            }

            Roof = reader.ReadString();
        }
    }
}
