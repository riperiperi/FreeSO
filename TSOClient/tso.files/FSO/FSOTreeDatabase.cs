using FSO.Files.Formats.IFF;
using FSO.Files.Formats.IFF.Chunks;
using FSO.Files.Utils;
using System.IO.Hashing;

namespace FSO.Files.FSO
{
    public class FSOTreeGroup
    {
        public uint BHAVHash;
        public ushort ID;
        public string Name;
        public byte[] TREE;
        public byte[] BHAV;

        public void Read(IoBuffer io, int version)
        {
            BHAVHash = io.ReadUInt32();
            ID = io.ReadUInt16();
            Name = io.ReadVariableLengthPascalString();

            var treeCount = io.ReadInt32();
            TREE = io.ReadBytes(treeCount);

            var bhavCount = io.ReadInt32();
            BHAV = io.ReadBytes(bhavCount);
        }

        public void Write(IoWriter io)
        {
            io.WriteUInt32(BHAVHash);
            io.WriteUInt16(ID);
            io.WriteVariableLengthPascalString(Name);

            io.WriteInt32(TREE.Length);
            io.WriteBytes(TREE);

            io.WriteInt32(BHAV.Length);
            io.WriteBytes(BHAV);
        }
    }

    public class FSOTreeDatabaseFile
    {
        public string Name;
        public string SemiglobalName;
        public bool IsGlobal => ObjectIds.Count == 0;
        public HashSet<uint> ObjectIds = new();
        public Dictionary<uint, FSOTreeGroup> TreeGroupByHash = new();

        public void Read(IoBuffer io, int version)
        {
            Name = io.ReadVariableLengthPascalString();
            bool hasSemiglobal = io.ReadInt32() != 0;
            if (hasSemiglobal)
            {
                SemiglobalName = io.ReadVariableLengthPascalString();
            }

            var idCount = io.ReadInt32();

            for (int i = 0; i < idCount; i++)
            {
                ObjectIds.Add(io.ReadUInt32());
            }

            var groupCount = io.ReadInt32();
            for (int i = 0; i < groupCount; i++)
            {
                var group = new FSOTreeGroup();
                group.Read(io, version);

                TreeGroupByHash[group.BHAVHash] = group;
            }
        }

        public void Write(IoWriter io)
        {
            io.WriteVariableLengthPascalString(Name);
            io.WriteInt32(SemiglobalName == null ? 0 : 1);
            if (SemiglobalName != null)
            {
                io.WriteVariableLengthPascalString(SemiglobalName);
            }

            io.WriteInt32(ObjectIds.Count);
            foreach (uint id in ObjectIds)
            {
                io.WriteUInt32(id);
            }

            io.WriteInt32(TreeGroupByHash.Count);
            foreach (var group in TreeGroupByHash.Values)
            {
                group.Write(io);
            }
        }
    }

    public class FSOTreeDatabase
    {
        private const int CURRENT_VERSION = 1;
        private int Version;
        public Dictionary<string, FSOTreeDatabaseFile> Files = new();

        public void Read(Stream stream)
        {
            using (var io = IoBuffer.FromStream(stream, ByteOrder.LITTLE_ENDIAN))
            {
                var ftre = io.ReadCString(4);
                if (ftre != "fTRE") throw new Exception("Invalid FSOTreeDatabase!");
                Version = io.ReadInt32();

                var fileCount = io.ReadInt32();

                for (int i = 0; i < fileCount; i++)
                {
                    var file = new FSOTreeDatabaseFile();

                    file.Read(io, Version);

                    Files[file.Name] = file;
                }
            }
        }

        public void Write(Stream stream)
        {
            using (var io = IoWriter.FromStream(stream, ByteOrder.LITTLE_ENDIAN))
            {
                io.WriteCString("fTRE", 4);
                io.WriteInt32(CURRENT_VERSION);

                io.WriteInt32(Files.Count);

                foreach (var file in Files.Values)
                {
                    file.Write(io);
                }
            }
        }

        public FSOTreeDatabaseFile GetOrAddFile(IffFile iff)
        {
            var lowercase = iff.Filename.ToLowerInvariant();
            
            if (!Files.TryGetValue(lowercase, out var file))
            {
                var semiglobal = iff.List<GLOB>()?.FirstOrDefault()?.Name;

                file = new FSOTreeDatabaseFile()
                {
                    Name = lowercase,
                    SemiglobalName = semiglobal
                };

                Files[lowercase] = file;
            }

            var objs = iff.List<OBJD>();

            if (objs != null)
            {
                foreach (var obj in objs)
                {
                    file.ObjectIds.Add(obj.GUID);
                }
            }

            return file;
        }

        private byte[] GetSanitizedBHAVData(BHAV bhav)
        {
            var data = new MemoryStream();

            var version = bhav.Version;
            bhav.Version = 0;

            bhav.Write(null, data);

            bhav.Version = version;

            return data.ToArray();
        }

        private uint HashData(byte[] data)
        {
            var hash = new XxHash32();
            hash.Reset();
            hash.Append(data);
            return hash.GetCurrentHashAsUInt32();
        }

        public int AddFromIff(IffFile file)
        {
            int sum = 0;
            file.RetainChunkData = true;

            var trees = file.List<TREE>();

            foreach (var tree in trees)
            {
                var bhav = file.Get<BHAV>(tree.ChunkID);

                if (bhav == null)
                {
                    continue;
                }

                var bhavData = GetSanitizedBHAVData(bhav);

                var hash32 = HashData(bhavData);

                var group = new FSOTreeGroup()
                {
                    ID = tree.ChunkID,
                    BHAVHash = hash32,
                    Name = bhav.ChunkLabel.TrimEnd('\0'),
                    TREE = tree.OriginalData,
                    BHAV = bhavData,
                };

                var entry = GetOrAddFile(file);
                entry.TreeGroupByHash[hash32] = group;

                sum++;
            }

            return sum;
        }

        private TREE CreateEmptyTree(BHAV bhav)
        {
            var result = new TREE();

            result.ChunkLabel = "";
            result.ChunkID = bhav.ChunkID;
            result.AddedByPatch = true;
            result.ChunkProcessed = true;
            result.RuntimeInfo = ChunkRuntimeState.Modified;
            result.ChunkType = "TREE";

            return result;
        }

        public TREE FindTreeFor(string filename, string semiglobalName, BHAV active)
        {
            if (active.OriginalData == null)
            {
                return null;
            }

            string sourceFilename;

            if (active.ChunkID < 4096)
            {
                // Global
                sourceFilename = "global.iff";
            }
            else if (active.ChunkID < 8192)
            {
                sourceFilename = filename;
            }
            else
            {
                sourceFilename = semiglobalName ?? filename;
            }

            if (sourceFilename != null && Files.TryGetValue(sourceFilename, out var dbFile))
            {
                var myData = GetSanitizedBHAVData(active);

                uint hash = HashData(myData);

                if (dbFile.TreeGroupByHash.TryGetValue(hash, out FSOTreeGroup group) && group.BHAV.SequenceEqual(myData))
                {
                    return FromGroup(active, group);
                }

                // A little more complicated - determine partial compatibility of trees with the same ID or name.

                var matchingId = dbFile.TreeGroupByHash.Values.FirstOrDefault(x => x.ID == active.ChunkID);

                if (matchingId != null)
                {
                    var diff = FirstDifference(myData, matchingId.BHAV);

                    if (diff == -1 || RoughlyMatches(active, matchingId.BHAV))
                    {
                        return FromGroup(active, matchingId);
                    }
                }
            }

            return null;
        }

        private TREE FromGroup(BHAV bhav, FSOTreeGroup group)
        {
            var candidate = CreateEmptyTree(bhav);
            using var candidateData = new MemoryStream(group.TREE);
            candidate.Read(null, candidateData);

            return candidate;
        }

        private bool RoughlyMatches(BHAV bhav, byte[] candidate)
        {
            try
            {
                var cBhav = new BHAV();
                using var mem = new MemoryStream(candidate);
                cBhav.Read(null, mem);

                // To be roughly similar, primitive types and their true/false attachments must be the same.
                // All instructions in the new BHAV must be accounted for.

                if (bhav.Instructions.Length > cBhav.Instructions.Length)
                {
                    return false;
                }

                for (int i = 0; i < bhav.Instructions.Length; i++)
                {
                    var myInst = bhav.Instructions[i];
                    var cInst = cBhav.Instructions[i];

                    if (myInst.Opcode != cInst.Opcode || myInst.TruePointer != cInst.TruePointer || myInst.FalsePointer != cInst.FalsePointer)
                    {
                        return false;
                    }
                }

                return true;
            }
            catch
            {
                
            }

            return false;
        }

        private int FirstDifference(byte[] first, byte[] second)
        {
            // Useful for debugging TREE differences to increase compatibility.

            var pairs = first.Take(second.Length).Select((left, index) => (left, second[index]));

            return pairs.ToList().FindIndex(x => x.left != x.Item2);
        }
    }
}
