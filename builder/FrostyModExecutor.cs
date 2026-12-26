// FrostyToolsuite contributors, GPL-3.0. FieldKit BF1 build-only adaptation by GPT-6.3 Astra / 开个玩啸, 2026-12-22. See README.md.
using Frosty.Controls;
using Frosty.Core;
using Frosty.Core.Mod;
using Frosty.Hash;
using FrostySdk;
using FrostySdk.Interfaces;
using FrostySdk.IO;
using FrostySdk.Managers;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Frosty.ModSupport
{
    public partial class FrostyModExecutor
    {
        private class ArchiveInfo
        {
            public byte[] Data;
            public int RefCount;
        }
        private class ModBundleInfo
        {
            public class ModBundleAction
            {
                public HashSet<string> Ebx = new HashSet<string>();
                public HashSet<string> Res = new HashSet<string>();
                public HashSet<Guid> Chunks = new HashSet<Guid>();

                public void AddEbx(string name)
                {
                    lock (Ebx)
                    {
                        Ebx.Add(name);
                    }
                }
                public void AddRes(string name)
                {
                    lock (Res)
                    {
                        Res.Add(name);
                    }
                }
                public void AddChunk(Guid guid)
                {
                    lock (Chunks)
                    {
                        Chunks.Add(guid);
                    }
                }
            }
            public int Name;
            public ModBundleAction Add = new ModBundleAction();
            public ModBundleAction Remove = new ModBundleAction();
            public ModBundleAction Modify = new ModBundleAction();
        }
        private class CasFileEntry
        {
            public ManifestFileInfo FileInfo;
            public ChunkAssetEntry Entry;
        }
        private class CasDataEntry
        {
            public string Catalog { get; }
            public bool HasEntries => dataRefs.Count != 0;

            private HashSet<Sha1> dataRefs = new HashSet<Sha1>();
            private Dictionary<Sha1, List<CasFileEntry>> fileInfos = new Dictionary<Sha1, List<CasFileEntry>>();

            public CasDataEntry(string inCatalog, params Sha1[] sha1)
            {
                Catalog = inCatalog;
                if (sha1.Length != 0)
                    dataRefs.UnionWith(sha1);
            }

            public void Add(Sha1 sha1, ChunkAssetEntry entry = null, ManifestFileInfo file = null)
            {
                if (!dataRefs.Contains(sha1))
                {
                    dataRefs.Add(sha1);
                    fileInfos.Add(sha1, new List<CasFileEntry>());
                }

                if (entry != null || file != null)
                    fileInfos[sha1].Add(new CasFileEntry() { Entry = entry, FileInfo = file });
            }

            public bool Contains(Sha1 sha1) => dataRefs.Contains(sha1);

            public IEnumerable<Sha1> EnumerateDataRefs()
            {
                foreach (Sha1 sha1 in dataRefs)
                    yield return sha1;
            }

            public IEnumerable<CasFileEntry> EnumerateFileInfos(Sha1 sha1)
            {
                if (!dataRefs.Contains(sha1))
                    yield break;
                if (!fileInfos.ContainsKey(sha1))
                    yield break;
                foreach (CasFileEntry fi in fileInfos[sha1])
                    yield return fi;
            }
        }
        private class CasDataInfo
        {
            private Dictionary<string, CasDataEntry> entries = new Dictionary<string, CasDataEntry>();
            public void Add(string catalog, Sha1 sha1, ChunkAssetEntry entry = null, ManifestFileInfo file = null)
            {
                if (!entries.ContainsKey(catalog))
                {
                    entries.Add(catalog, new CasDataEntry(catalog));
                }
                entries[catalog].Add(sha1, entry, file);
            }

            public IEnumerable<CasDataEntry> EnumerateEntries()
            {
                foreach (CasDataEntry entry in entries.Values)
                    yield return entry;
            }

            public int GetEntryCount()
            {
                return entries.Count;
            }
        }

        [JsonObject(NamingStrategyType = typeof(SnakeCaseNamingStrategy))]
        private class ModInfo
        {
            public string Name { get; set; }
            public string Version { get; set; }
            public string Category { get; set; }
            public string Link { get; set; }
            public string FileName { get; set; }


            public override bool Equals(object obj)
            {
                if (obj is ModInfo other)
                {
                    return Equals(other);
                }

                return false;
            }

            public bool Equals(ModInfo other)
            {
                return Name == other.Name && Version == other.Version && Category == other.Category && FileName == other.FileName;
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hashCode = (Name != null ? Name.GetHashCode() : 0);
                    hashCode = (hashCode * 397) ^ (Version != null ? Version.GetHashCode() : 0);
                    hashCode = (hashCode * 397) ^ (Category != null ? Category.GetHashCode() : 0);
                    return hashCode;
                }
            }
        }

        private struct SymLinkStruct
        {
            public readonly string dest;
            public readonly string src;
            public readonly bool isFolder;

            public SymLinkStruct(string inDst, string inSrc, bool inFolder)
            {
                dest = inDst;
                src = inSrc;
                isFolder = inFolder;
            }
        };

        private FileSystem fs;
        private ResourceManager rm;
        private AssetManager am;
        private ILogger logger;

        private static ICustomActionHandler UnsupportedHandler() { throw new FieldKitBuilder.HandlerRequired(); }
        private List<string> addedSuperBundles = new List<string>();

        private ConcurrentDictionary<int, ModBundleInfo> modifiedBundles = new ConcurrentDictionary<int, ModBundleInfo>();
        private ConcurrentDictionary<int, HashSet<string>> addedBundles = new ConcurrentDictionary<int, HashSet<string>>();

        private ConcurrentDictionary<string, EbxAssetEntry> modifiedEbx = new ConcurrentDictionary<string, EbxAssetEntry>(StringComparer.OrdinalIgnoreCase);
        private ConcurrentDictionary<string, ResAssetEntry> modifiedRes = new ConcurrentDictionary<string, ResAssetEntry>();
        private ConcurrentDictionary<Guid, ChunkAssetEntry> modifiedChunks = new ConcurrentDictionary<Guid, ChunkAssetEntry>();

        private ConcurrentDictionary<Sha1, ArchiveInfo> archiveData = new ConcurrentDictionary<Sha1, ArchiveInfo>();
        private int numArchiveEntries = 0;
        private int numTasks;

        private CasDataInfo casData = new CasDataInfo();
        private static int chunksBundleHash = Fnv1.HashString("chunks");
        private Dictionary<int, Dictionary<int, Dictionary<uint, CatResourceEntry>>> resources = new Dictionary<int, Dictionary<int, Dictionary<uint, CatResourceEntry>>>();
        private string modDirName = "ModData";

        public ILogger Logger { get => logger; set => logger = value; }

        private Dictionary<int, Dictionary<uint, CatResourceEntry>> LoadCatalog(string filename, out int catFileHash)
        {
            catFileHash = 0;
            string fullPath = fs.ResolvePath(filename);
            if (!File.Exists(fullPath))
                return null;

            catFileHash = Fnv1.HashString(fullPath.ToLower());
            Dictionary<int, Dictionary<uint, CatResourceEntry>> resources = new Dictionary<int, Dictionary<uint, CatResourceEntry>>();
            using (CatReader reader = new CatReader(new FileStream(fullPath, FileMode.Open, FileAccess.Read), fs.CreateDeobfuscator()))
            {
                for (int i = 0; i < reader.ResourceCount; i++)
                {
                    CatResourceEntry entry = reader.ReadResourceEntry();
                    if (!resources.ContainsKey(entry.ArchiveIndex))
                        resources.Add(entry.ArchiveIndex, new Dictionary<uint, CatResourceEntry>());
                    resources[entry.ArchiveIndex].Add(entry.Offset, entry);
                }
            }

            return resources;
        }

        private void ReportProgress(int current, int total)
        {
            if (total > 0)
            {
                Logger.Log("progress:" + current / (float)total * 100d);
            }
        }

        private int HashBundle(BundleEntry bentry)
        {
            int hash = Fnv1.HashString(bentry.Name.ToLower());

            if (bentry.Name.Length == 8 && int.TryParse(bentry.Name, System.Globalization.NumberStyles.HexNumber, null, out int tmp))
                hash = tmp;

            return hash;
        }

        private readonly LocalizationPlan textPlan = new LocalizationPlan();

        private void ProcessModResources(IResourceContainer fmod)
        {
            // Bundle whitelist may not contain the chunk bundle. This adds it to prevent issues
            if (App.WhitelistedBundles.Count != 0)
            {
                App.WhitelistedBundles.Add(chunksBundleHash);
            }


            Parallel.ForEach(fmod.Resources, new ParallelOptions() { MaxDegreeOfParallelism = Environment.ProcessorCount }, resource =>
            {
                // pull existing bundles from asset manager
                HashSet<int> bundles = new HashSet<int>();

                // Preserve bundle links on reference-only resources without replacing generated data.
                if (!(fmod is RuntimeResources) && textPlan.ReferenceOnly(resource))
                    goto label_add_bundles;

                if (resource.Type == ModResourceType.Bundle)
                {
                    BundleEntry bEntry = new BundleEntry();
                    resource.FillAssetEntry(bEntry);

                    var added = addedBundles.GetOrAdd(bEntry.SuperBundleId, _ => new HashSet<string>());
                    lock (added) added.Add(bEntry.Name);
                }
                else if (resource.Type == ModResourceType.Ebx)
                {
                    if (resource.IsModified || !modifiedEbx.ContainsKey(resource.Name))
                    {
                        if (resource.HasHandler)
                        {
                            HandlerExtraData extraData;
                            byte[] data = fmod.GetResourceData(resource);

                            if (modifiedEbx.TryGetValue(resource.Name, out EbxAssetEntry entry))
                            {
                                extraData = entry.ExtraData as HandlerExtraData ?? throw new LocalizationError("LOC_MIX");
                            }
                            else
                            {
                                entry = new EbxAssetEntry();
                                extraData = new HandlerExtraData();

                                resource.FillAssetEntry(entry);
                                // the rest of the chunk will be populated via the handler

                                extraData.Handler = Localization.Create();

                                // add in existing bundles
                                var ebxEntry = am.GetEbxEntry(resource.Name);
                                if (ebxEntry == null) throw new LocalizationError("LOC_TARGET");
                                foreach (int bid in ebxEntry.Bundles)
                                {
                                    bundles.Add(HashBundle(am.GetBundleEntry(bid)));
                                }

                                entry.ExtraData = extraData;
                                modifiedEbx.TryAdd(resource.Name, entry);
                            }

                            // merge new and old data together
                            extraData.Data = Localization.Merge(extraData.Data, data, resource.Sha1);
                        }
                        else
                        {
                            if (modifiedEbx.TryGetValue(resource.Name, out EbxAssetEntry existingEntry))
                            {
                                if (existingEntry.ExtraData != null)
                                    throw new LocalizationError("LOC_MIX");
                                if (existingEntry.Sha1 == resource.Sha1)
                                    goto label_add_bundles;

                                if (!archiveData.ContainsKey(existingEntry.Sha1))
                                {
                                    return;
                                }

                                archiveData[existingEntry.Sha1].RefCount--;
                                if (archiveData[existingEntry.Sha1].RefCount == 0)
                                    archiveData.TryRemove(existingEntry.Sha1, out _);

                                modifiedEbx.TryRemove(resource.Name, out _);
                                numArchiveEntries--;
                            }

                            EbxAssetEntry entry = new EbxAssetEntry();
                            resource.FillAssetEntry(entry);

                            byte[] data = fmod.GetResourceData(resource);
                            var ebxEntry = am.GetEbxEntry(resource.Name);

                            if (data == null)
                            {
                                data = NativeReader.ReadInStream(am.GetRawStream(ebxEntry));

                                entry.Sha1 = ebxEntry.Sha1;
                                entry.OriginalSize = ebxEntry.OriginalSize;
                            }
                            else if (ebxEntry != null)
                            {
                                // add in existing bundles
                                foreach (int bid in ebxEntry.Bundles)
                                {
                                    bundles.Add(HashBundle(am.GetBundleEntry(bid)));
                                }
                            }

                            entry.Size = data.Length;

                            modifiedEbx.TryAdd(entry.Name, entry);
                            if (!archiveData.TryAdd(entry.Sha1, new ArchiveInfo() { Data = data, RefCount = 1 }))
                                archiveData[entry.Sha1].RefCount++;
                            numArchiveEntries++;
                        }
                    }
                }
                else if (resource.Type == ModResourceType.Res)
                {
                    if (resource.IsModified || !modifiedRes.ContainsKey(resource.Name))
                    {
                        if (resource.HasHandler)
                        {
                            HandlerExtraData extraData;
                            byte[] data = fmod.GetResourceData(resource);

                            if (modifiedRes.TryGetValue(resource.Name, out ResAssetEntry entry))
                            {
                                extraData = (HandlerExtraData)entry.ExtraData;
                            }
                            else
                            {
                                entry = new ResAssetEntry();
                                extraData = new HandlerExtraData();

                                resource.FillAssetEntry(entry);
                                // the rest of the chunk will be populated via the handler

                                ICustomActionHandler handler = UnsupportedHandler();
                                if (handler != null)
                                    extraData.Handler = handler;

                                // add in existing bundles
                                var resEntry = am.GetResEntry(resource.Name);
                                foreach (int bid in resEntry.Bundles)
                                {
                                    bundles.Add(HashBundle(am.GetBundleEntry(bid)));
                                }

                                entry.ExtraData = extraData;
                                modifiedRes.TryAdd(resource.Name, entry);
                            }

                            // merge new and old data together
                            if (extraData != null)
                                extraData.Data = extraData.Handler.Load(extraData.Data, data);
                        }
                        else
                        {
                            if (modifiedRes.TryGetValue(resource.Name, out ResAssetEntry existingEntry))
                            {
                                if (existingEntry.ExtraData != null)
                                    goto label_add_bundles;
                                if (existingEntry.Sha1 == resource.Sha1)
                                    goto label_add_bundles;

                                if (!archiveData.ContainsKey(existingEntry.Sha1))
                                {
                                    return;
                                }

                                archiveData[existingEntry.Sha1].RefCount--;
                                if (archiveData[existingEntry.Sha1].RefCount == 0)
                                    archiveData.TryRemove(existingEntry.Sha1, out _);

                                modifiedRes.TryRemove(resource.Name, out _);
                                numArchiveEntries--;
                            }

                            ResAssetEntry entry = new ResAssetEntry();
                            resource.FillAssetEntry(entry);

                            byte[] data = fmod.GetResourceData(resource);
                            var resEntry = am.GetResEntry(resource.Name);

                            if (data == null)
                            {
                                data = NativeReader.ReadInStream(am.GetRawStream(resEntry));

                                entry.Sha1 = resEntry.Sha1;
                                entry.OriginalSize = resEntry.OriginalSize;
                                entry.ResMeta = resEntry.ResMeta;
                                entry.ResRid = resEntry.ResRid;
                                entry.ResType = resEntry.ResType;
                            }
                            else if (resEntry != null)
                            {
                                // add in existing bundles
                                foreach (int bid in resEntry.Bundles)
                                {
                                    bundles.Add(HashBundle(am.GetBundleEntry(bid)));
                                }
                            }

                            entry.Size = data.Length;

                            modifiedRes.TryAdd(entry.Name, entry);
                            if (!archiveData.TryAdd(entry.Sha1, new ArchiveInfo() { Data = data, RefCount = 1 }))
                                archiveData[entry.Sha1].RefCount++;
                            numArchiveEntries++;
                        }
                    }
                }
                else if (resource.Type == ModResourceType.Chunk)
                {
                    Guid guid = new Guid(resource.Name);
                    if (resource.IsModified || !modifiedChunks.ContainsKey(guid))
                    {
                        if (resource.HasHandler)
                        {
                            HandlerExtraData extraData;
                            byte[] data = fmod.GetResourceData(resource);

                            if (modifiedChunks.TryGetValue(guid, out ChunkAssetEntry entry))
                            {
                                extraData = (HandlerExtraData)entry.ExtraData;
                            }
                            else
                            {
                                entry = new ChunkAssetEntry();
                                extraData = new HandlerExtraData();

                                entry.Id = guid;
                                entry.IsTocChunk = resource.IsTocChunk;
                                // the rest of the chunk will be populated via the handler

                                if ((uint)resource.Handler == 0xBD9BFB65)
                                {
                                    // hack to ensure handler for legacy assets is set properly
                                    extraData.Handler = new Frosty.Core.Handlers.LegacyCustomActionHandler();
                                }
                                else
                                {
                                    ICustomActionHandler handler = UnsupportedHandler();
                                    if (handler != null)
                                        extraData.Handler = handler;
                                }

                                // add in existing bundles
                                var chunkEntry = am.GetChunkEntry(guid);
                                bundles.Add(chunksBundleHash);
                                foreach (int bid in chunkEntry.Bundles)
                                {
                                    bundles.Add(HashBundle(am.GetBundleEntry(bid)));
                                }

                                entry.ExtraData = extraData;
                                modifiedChunks.TryAdd(guid, entry);
                            }

                            // merge new and old data together
                            extraData.Data = extraData.Handler.Load(extraData.Data, data);
                        }
                        else
                        {
                            if (modifiedChunks.TryGetValue(guid, out ChunkAssetEntry existingEntry))
                            {
                                if (existingEntry.ExtraData != null)
                                    goto label_add_bundles;
                                if (existingEntry.Sha1 == resource.Sha1)
                                    goto label_add_bundles;

                                if (!archiveData.ContainsKey(existingEntry.Sha1))
                                {
                                    return;
                                }

                                archiveData[existingEntry.Sha1].RefCount--;
                                if (archiveData[existingEntry.Sha1].RefCount == 0)
                                    archiveData.TryRemove(existingEntry.Sha1, out _);

                                modifiedChunks.TryRemove(guid, out _);
                                numArchiveEntries--;
                            }

                            ChunkAssetEntry entry = new ChunkAssetEntry();
                            resource.FillAssetEntry(entry);

                            byte[] data = fmod.GetResourceData(resource);
                            var chunkEntry = am.GetChunkEntry(guid);

                            if (data == null)
                            {
                                data = NativeReader.ReadInStream(am.GetRawStream(chunkEntry));

                                entry.Sha1 = (chunkEntry.Sha1 == Sha1.Zero) ? Utils.GenerateSha1(data) : chunkEntry.Sha1;
                                entry.OriginalSize = chunkEntry.OriginalSize;
                                entry.LogicalSize = chunkEntry.LogicalSize;
                                entry.LogicalOffset = chunkEntry.LogicalOffset;
                                entry.RangeStart = chunkEntry.RangeStart;
                                entry.RangeEnd = chunkEntry.RangeEnd;

                                if (chunkEntry.LogicalOffset != 0 && chunkEntry.RangeStart == 0)
                                {
                                    // need to calculate range start, since manifest bundle layouts don't store it directly
                                    // however it is used to store chunk portions in bundles
                                    // @todo: Move to mod export

                                    using (NativeReader reader = new NativeReader(new MemoryStream(data)))
                                    {
                                        long uncompressedSize = entry.LogicalOffset + entry.LogicalSize;
                                        long uncompressedBundledSize = (entry.LogicalOffset & 0xFFFF) | entry.LogicalSize;
                                        long logicalOffset = uncompressedSize - uncompressedBundledSize;
                                        uint size = 0;

                                        while (true)
                                        {
                                            int decompressedSize = reader.ReadInt(Endian.Big);
                                            ushort compressionType = reader.ReadUShort();
                                            int bufferSize = reader.ReadUShort(Endian.Big);

                                            int flags = ((compressionType & 0xFF00) >> 8);

                                            if ((flags & 0x0F) != 0)
                                                bufferSize = ((flags & 0x0F) << 0x10) + bufferSize;
                                            if ((decompressedSize & 0xFF000000) != 0)
                                                decompressedSize &= 0x00FFFFFF;

                                            logicalOffset -= decompressedSize;
                                            if (logicalOffset < 0)
                                                break;

                                            compressionType = (ushort)(compressionType & 0x7F);
                                            if (compressionType == 0x00)
                                                bufferSize = decompressedSize;

                                            size += (uint)(bufferSize + 8);
                                            reader.Position += bufferSize;
                                        }

                                        entry.RangeStart = size;
                                        entry.RangeEnd = (uint)data.Length;
                                    }
                                }

                                if (ProfilesLibrary.DataVersion == (int)ProfileVersion.StarWarsBattlefrontII || ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield5)
                                {
                                    if (fs.GetManifestChunk(chunkEntry.Id) != null)
                                    {
                                        entry.TocChunkSpecialHack = true;
                                        if (chunkEntry.Bundles.Count == 0)
                                            resource.ClearAddedBundles();
                                    }
                                }
                            }
                            else if (chunkEntry != null)
                            {
                                // add in existing bundles
                                bundles.Add(chunksBundleHash);
                                foreach (int bid in chunkEntry.Bundles)
                                {
                                    bundles.Add(HashBundle(am.GetBundleEntry(bid)));
                                }
                            }

                            entry.Size = data.Length;

                            modifiedChunks.TryAdd(guid, entry);
                            if (!archiveData.TryAdd(entry.Sha1, new ArchiveInfo() { Data = data, RefCount = 1 }))
                                archiveData[entry.Sha1].RefCount++;
                            numArchiveEntries++;
                        }
                    }
                    else
                    {
                        if (ProfilesLibrary.DataVersion == (int)ProfileVersion.StarWarsBattlefrontII || ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield5)
                        {
                            var chunkEntry = am.GetChunkEntry(guid);
                            var entry = modifiedChunks[guid];

                            if (fs.GetManifestChunk(chunkEntry.Id) != null)
                            {
                                entry.TocChunkSpecialHack = true;
                                if (chunkEntry.Bundles.Count == 0)
                                    resource.ClearAddedBundles();
                            }
                        }
                    }
                }

                // modified bundle actions (these are pulled from the asset manager during applying)
                foreach (int bundleHash in bundles)
                {
                    // Skips bundle if the whitelist has more than one element and doesn't contain the bundle hash
                    if (App.WhitelistedBundles.Count != 0 && !App.WhitelistedBundles.Contains(bundleHash))
                    {
                        continue;
                    }

                    modifiedBundles.TryAdd(bundleHash, new ModBundleInfo() { Name = bundleHash });

                    ModBundleInfo modBundle = modifiedBundles[bundleHash];
                    switch (resource.Type)
                    {
                        case ModResourceType.Ebx: modBundle.Modify.AddEbx(resource.Name); break;
                        case ModResourceType.Res: modBundle.Modify.AddRes(resource.Name); break;
                        case ModResourceType.Chunk: modBundle.Modify.AddChunk(new Guid(resource.Name)); break;
                    }
                }

                label_add_bundles:
                // add bundle actions (these are stored in the mod)
                foreach (int bundleHash in resource.AddedBundles)
                {
                    // Skips bundle if the whitelist has more than one element and doesn't contain the bundle hash
                    if (App.WhitelistedBundles.Count != 0 && !App.WhitelistedBundles.Contains(bundleHash))
                    {
                        continue;
                    }

                    modifiedBundles.TryAdd(bundleHash, new ModBundleInfo() { Name = bundleHash });

                    ModBundleInfo modBundle = modifiedBundles[bundleHash];
                    switch (resource.Type)
                    {
                        case ModResourceType.Ebx: modBundle.Add.AddEbx(resource.Name); break;
                        case ModResourceType.Res: modBundle.Add.AddRes(resource.Name); break;
                        case ModResourceType.Chunk: modBundle.Add.AddChunk(new Guid(resource.Name)); break;
                    }
                }
            });
        }

        public int Run(FileSystem inFs, CancellationToken cancelToken, ILogger inLogger, string rootPath, string modPackName, string additionalArgs, params string[] modPaths)
        {
            modDirName = Path.GetFullPath(modPackName);
            fs = inFs;
            Logger = inLogger;
            string modDataPath = modDirName + "\\";
            if(Directory.Exists(modDirName)) throw new IOException("构建目录已经存在");
            string patchPath = "Patch";
            Stopwatch watch = new Stopwatch();
            watch.Start();

            cancelToken.ThrowIfCancellationRequested();
            Logger.Log("Loading Mods");
            {
                cancelToken.ThrowIfCancellationRequested();
                Logger.Log("Initializing Resources");

                rm = new ResourceManager(fs);
                rm.SetLogger(logger);
                rm.Initialize();

                cancelToken.ThrowIfCancellationRequested();
                Logger.Log("Loading " + ProfilesLibrary.CacheName + ".cache");

                am = new AssetManager(fs, rm);
                am.SetLogger(logger);
                FieldKitBuilder.Phase = "INDEX";
                am.Initialize(additionalStartup: false);
                FieldKitBuilder.Phase = "MODS";

                cancelToken.ThrowIfCancellationRequested();
                Logger.Log("Loading Mods");
                App.Logger.Log("Loading Mods");

                // Get Full Modlist
                List<FrostyMod> modList = new List<FrostyMod>();
                foreach (string path in modPaths)
                {
                    FieldKitBuilder.Step = "OPEN";
                    FieldKitBuilder.ModNumber = modList.Count + 1;
                    FileInfo fi = new FileInfo(Path.Combine(rootPath, path));

                    if (!fi.Extension.Equals(".fbmod", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                    modList.Add(new FrostyMod(fi.FullName));
                }

                FieldKitBuilder.Step = "RESOURCES";
                textPlan.Check(modList, am);

                // Load Mod Resources
                int currentMod = 0;
                foreach (FrostyMod mod in modList)
                {
                    FieldKitBuilder.Step = "RESOURCES";
                    FieldKitBuilder.ModNumber = currentMod + 1;
                    Logger.Log($"Loading Mods ({mod.ModDetails?.Title ?? mod.Filename.Replace(".fbmod", "")})");
                    if (mod.NewFormat)
                    {
                        ProcessModResources(mod);
                    }
                    else
                    {
                    throw new InvalidDataException("不支持旧格式");
                    }
                    ReportProgress(currentMod++, modList.Count);
                }

                FieldKitBuilder.ModNumber = 0;
                FieldKitBuilder.Step = "MERGE";
                Logger.Log("Applying Handlers");
                App.Logger.Log("Applying Handlers");

                // apply handlers
                RuntimeResources runtimeResources = new RuntimeResources();

                List<AssetEntry> assetEntries = new List<AssetEntry>();
                assetEntries.AddRange(modifiedEbx.Values);
                assetEntries.AddRange(modifiedRes.Values);
                assetEntries.AddRange(modifiedChunks.Values);

                int currentResource = 0;
                // RuntimeResources appends to paired lists. Keep the handler phase ordered.
                foreach (var entry in assetEntries)
                {
                    if (entry.ExtraData is HandlerExtraData handlerExtaData)
                    {
                        byte[] data;
                        if (entry is EbxAssetEntry)
                        {
                            data = Localization.Apply(handlerExtaData.Handler, entry, am, runtimeResources, handlerExtaData.Data);
                            if (!textPlan.Matches(entry.Name, runtimeResources.Resources.Last().Name))
                                throw new LocalizationError("LOC_TARGET");
                        }
                        else
                            handlerExtaData.Handler.Modify(entry, am, runtimeResources, handlerExtaData.Data, out data);

                        if (!archiveData.TryAdd(entry.Sha1, new ArchiveInfo() { Data = data, RefCount = 1 }))
                            archiveData[entry.Sha1].RefCount++;
                    }
                    ReportProgress(currentResource++, assetEntries.Count);
                }

                // process any new resources added during custom handler modification
                ProcessModResources(runtimeResources);

                cancelToken.ThrowIfCancellationRequested();
                List<SymLinkStruct> cmdArgs = new List<SymLinkStruct>();
                fs.ResetManifest();
                        FieldKitBuilder.Phase = "WRITE";
                        FieldKitBuilder.Step = "OUTPUT";
                        Logger.Log("Creating ModData");

                        // create mod path
                        Directory.CreateDirectory(FieldKitBuilder.Output(modDataPath));
                Directory.CreateDirectory(FieldKitBuilder.Output(Path.Combine(modDataPath,patchPath)));
                // add cas files to link
                foreach (string catalog in fs.Catalogs)
                {
                    string path = fs.ResolvePath("native_patch/" + catalog + "/cas.cat");
                    if (!File.Exists(path))
                        continue;

                    FileInfo catInfo = new FileInfo(path);
                    string destPath = FieldKitBuilder.PatchDirectory(modDataPath,fs.BasePath,catInfo.Directory.FullName);

                    if (!Directory.Exists(destPath))
                        Directory.CreateDirectory(FieldKitBuilder.Output(destPath));

                    foreach (FileInfo fi in catInfo.Directory.GetFiles())
                    {
                        string tempPath = Path.Combine(destPath, fi.Name);
                        if (fi.Extension == ".cas")
                        {
                            if (File.Exists(tempPath))
                                continue;
                            cmdArgs.Add(new SymLinkStruct(tempPath, fi.FullName, false));
                        }
                        else if (fi.Extension == ".cat")
                            fi.CopyTo(tempPath, false);
                    }
                }
                FieldKitBuilder.ReferenceFiles(fs.BasePath,modDataPath,cmdArgs.Select(x=>Tuple.Create(x.src,x.dest)));
                // set max threads to processor amount (stop hitching)
                ThreadPool.GetMaxThreads(out int workerThreads, out int completionPortThreads);
                ThreadPool.SetMaxThreads(Environment.ProcessorCount, completionPortThreads);

                // modify tocs and sbs
                cancelToken.ThrowIfCancellationRequested();
                Logger.Log("Applying Mods");
                App.Logger.Log("Applying Mods");

                cmdArgs.Clear();

                {
                    List<SuperBundleAction> actions = new List<SuperBundleAction>();
                    ManualResetEvent doneEvent = new ManualResetEvent(false);

                    int totalTasks = 0;
                    foreach (string superBundle in fs.SuperBundles)
                    {
                        if (fs.ResolvePath(superBundle + ".toc") == "")
                            continue;

                        SuperBundleAction action = new SuperBundleAction(superBundle, doneEvent, this, modDirName + "/" + patchPath, cancelToken);
                        ThreadPool.QueueUserWorkItem(action.ThreadPoolCallback, null);
                        actions.Add(action);
                        numTasks++;
                        totalTasks++;
                    }

                    foreach (string superBundle in addedSuperBundles)
                    {
                        SuperBundleAction action = new SuperBundleAction(superBundle, doneEvent, this, modDirName + "/" + patchPath, cancelToken);
                        ThreadPool.QueueUserWorkItem(action.ThreadPoolCallback, null);
                        actions.Add(action);
                        numTasks++;
                        totalTasks++;
                    }

                    while (numTasks != 0)
                    {
                        // show progress
                        cancelToken.ThrowIfCancellationRequested();
                        ReportProgress(totalTasks - numTasks, totalTasks);
                        Thread.Sleep(1);
                    }

                    foreach (SuperBundleAction completedAction in actions)
                    {
                        if (completedAction.HasErrored)
                        {
                            // if any of the threads caused an exception, throw it to the global handler
                            // as the game data is now in an inconsistent state
                            throw completedAction.Exception;
                        }

                        if (!completedAction.TocModified)
                        {
                            string srcPath = fs.ResolvePath(completedAction.SuperBundle + ".toc");
                            FileInfo sbFi = new FileInfo(modDataPath + patchPath + "/" + completedAction.SuperBundle + ".toc");

                            if (!Directory.Exists(sbFi.DirectoryName))
                                Directory.CreateDirectory(FieldKitBuilder.Output(sbFi.DirectoryName));

                            cmdArgs.Add(new SymLinkStruct(sbFi.FullName, srcPath, false));
                        }

                        if (!completedAction.SbModified)
                        {
                            string srcPath = fs.ResolvePath(completedAction.SuperBundle + ".sb");
                            FileInfo sbFi = new FileInfo(modDataPath + patchPath + "/" + completedAction.SuperBundle + ".sb");

                            if (!Directory.Exists(sbFi.DirectoryName))
                                Directory.CreateDirectory(FieldKitBuilder.Output(sbFi.DirectoryName));

                            cmdArgs.Add(new SymLinkStruct(sbFi.FullName, srcPath, false));
                        }

                        if (completedAction.CasRefs.Count != 0)
                        {
                            string catalogPath = fs.GetCatalogFromSuperBundle(completedAction.SuperBundle);
                            for (int i = 0; i < completedAction.CasRefs.Count; i++)
                                casData.Add(catalogPath, completedAction.CasRefs[i]);
                        }
                    }
                }

                cancelToken.ThrowIfCancellationRequested();
                FieldKitBuilder.ReferenceFiles(fs.BasePath,modDataPath,cmdArgs.Select(x=>Tuple.Create(x.src,x.dest)));
                // reset threadpool
                ThreadPool.SetMaxThreads(workerThreads, completionPortThreads);

                Logger.Log("Writing Archive Data");
                App.Logger.Log("Writing Archive Data");

                int totalEntries = casData.GetEntryCount();
                int currentEntry = 0;
                ReportProgress(currentEntry, totalEntries);

                // write out cas and modify cats
                foreach (CasDataEntry entry in casData.EnumerateEntries())
                {
                    if (!entry.HasEntries)
                        continue;

                    cancelToken.ThrowIfCancellationRequested();
                    if (!File.Exists(modDataPath + patchPath + "\\" + entry.Catalog + "\\cas.cat"))
                    {
                        if (!File.Exists(fs.BasePath + "data\\" + entry.Catalog + "\\cas.cat"))
                            continue;

                        using (NativeReader reader = new NativeReader(new FileStream(fs.BasePath + "data\\" + entry.Catalog + "\\cas.cat", FileMode.Open, FileAccess.Read)))
                        {
                            FileInfo fi = new FileInfo(modDataPath + patchPath + "\\" + entry.Catalog + "\\cas.cat");
                            if (!fi.Directory.Exists)
                                Directory.CreateDirectory(FieldKitBuilder.Output(fi.Directory.FullName));

                            using (NativeWriter writer = new NativeWriter(new FileStream(FieldKitBuilder.Output(modDataPath + patchPath + "\\" + entry.Catalog + "\\cas.cat"), FileMode.Create)))
                            {
                                writer.Write(reader.ReadBytes(0x23C));
                                writer.Write(0x00);
                                writer.Write(0x00);
                                if (ProfilesLibrary.DataVersion == (int)ProfileVersion.MassEffectAndromeda || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa17 || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa18 || ProfilesLibrary.DataVersion == (int)ProfileVersion.StarWarsBattlefrontII || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeedPayback || ProfilesLibrary.DataVersion == (int)ProfileVersion.Madden19 || ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield5)
                                {
                                    writer.Write(0x00);
                                    writer.Write(0x00);
                                    writer.Write(-1);
                                    writer.Write(-1);
                                }
                            }
                        }
                    }

                    WriteArchiveData(modDataPath + patchPath + "\\" + entry.Catalog, entry);

                    ReportProgress(currentEntry++, totalEntries);
                }

                cancelToken.ThrowIfCancellationRequested();

                Logger.Log("Writing Manifest");
                App.Logger.Log("Writing Manifest");

                // finally copy in the left over patch data
                CopyFileIfRequired(fs.BasePath + patchPath + "/initfs_win32", modDataPath + patchPath + "/initfs_win32");
                {
                    DbObject layout = null;
                    using (DbReader reader = new DbReader(new FileStream(fs.ResolvePath("layout.toc"), FileMode.Open, FileAccess.Read), fs.CreateDeobfuscator()))
                        layout = reader.ReadDbObject();
                    string layoutLocation = modDataPath + patchPath + "/layout.toc";
                    using (DbWriter writer = new DbWriter(new FileStream(FieldKitBuilder.Output(layoutLocation), FileMode.Create), true))
                        writer.Write(layout);
                }
                // create the frosty mod list file
                File.WriteAllText(Path.Combine(modDataPath, patchPath, "mods.json"), JsonConvert.SerializeObject(GenerateModInfoList(modPaths, rootPath), Formatting.Indented));

                // stopwatch
                watch.Stop();
                App.Logger.Log($"Applied Mods in {watch.Elapsed.Minutes}m {watch.Elapsed.Seconds}s");
            }
            return 0;
        }
        private List<ModInfo> GenerateModInfoList(string[] modPaths, string rootPath)
        {
            List<ModInfo> modInfoList = new List<ModInfo>();

            foreach (string path in modPaths)
            {
                FileInfo fi = new FileInfo(Path.Combine(rootPath, path));
                FrostyMod fmod = new FrostyMod(fi.FullName);
                ModInfo modInfo;

                if (fmod.NewFormat)
                {
                    modInfo = new ModInfo
                    {
                        Name = fmod.ModDetails.Title,
                        Version = fmod.ModDetails.Version,
                        Category = fmod.ModDetails.Category,
                        Link = fmod.ModDetails.Link,
                        FileName = path
                    };
                }
                else throw new InvalidDataException();
                modInfoList.Add(modInfo);
            }
            return modInfoList;
        }

        private void WriteArchiveData(string catalog, CasDataEntry casDataEntry)
        {
            List<int> casEntries = new List<int>();
            int casIndex = 1;
            int totalSize = 0;

            // find the next available cas
            while (File.Exists(string.Format("{0}\\cas_{1}.cas", catalog, casIndex.ToString("D2"))))
                casIndex++;

            // write data to cas
            Stream currentCasStream = null;
            foreach (Sha1 sha1 in casDataEntry.EnumerateDataRefs())
            {
                ArchiveInfo info = archiveData[sha1];

                int casMaxBytes = 536870912;
                string defaultCasLimit = "1GB"; switch (defaultCasLimit)
                {
                    case "1GB": casMaxBytes = 1073741824; break;
                    case "512MB": casMaxBytes = 536870912; break;
                    case "256MB": casMaxBytes = 268435456; break;
                }

                // if cas exceeds max size, create a new one (incrementing index)
                if (currentCasStream == null || ((totalSize + info.Data.Length) > casMaxBytes))
                {
                    if (currentCasStream != null)
                    {
                        currentCasStream.Dispose();
                        casIndex++;
                    }

                    FileInfo casFi = new FileInfo(string.Format("{0}\\cas_{1}.cas", catalog, casIndex.ToString("D2")));
                    Directory.CreateDirectory(FieldKitBuilder.Output(casFi.DirectoryName));

                    currentCasStream = new FileStream(FieldKitBuilder.Output(casFi.FullName), FileMode.CreateNew, FileAccess.Write);
                    totalSize = 0;
                }

                if (ProfilesLibrary.DataVersion == (int)ProfileVersion.DragonAgeInquisition || ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield4 || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeed || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeedRivals)
                {
                    byte[] tmpBuf = new byte[0x20];
                    using (NativeWriter tmpWriter = new NativeWriter(new MemoryStream(tmpBuf)))
                    {
                        tmpWriter.Write(0xF00FCEFA);
                        tmpWriter.Write(sha1);
                        tmpWriter.Write((long)info.Data.Length);
                    }
                    currentCasStream.Write(tmpBuf, 0, 0x20);
                    totalSize += 0x20;
                }

                foreach (CasFileEntry casEntry in casDataEntry.EnumerateFileInfos(sha1))
                {
                    if (casEntry.Entry != null && casEntry.Entry.RangeStart != 0 && !casEntry.FileInfo.isChunk)
                    {
                        casEntry.FileInfo.offset = (uint)(currentCasStream.Position + casEntry.Entry.RangeStart);
                        casEntry.FileInfo.size = (casEntry.Entry.RangeEnd - casEntry.Entry.RangeStart);
                    }
                    else
                    {
                        casEntry.FileInfo.offset = (uint)currentCasStream.Position;
                        casEntry.FileInfo.size = info.Data.Length;
                    }

                    if (ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield5)
                    {
                        casEntry.FileInfo.file = new ManifestFileRef(casEntry.FileInfo.file.CatalogIndex, false, casIndex);
                    }
                    else
                    {
                        casEntry.FileInfo.file = new ManifestFileRef(casEntry.FileInfo.file.CatalogIndex, true, casIndex);
                    }
                }

                currentCasStream.Write(info.Data, 0, info.Data.Length);

                casEntries.Add(casIndex);
                totalSize += info.Data.Length;
            }
            currentCasStream.Dispose();

            FileInfo fi = new FileInfo(string.Format("{0}\\cas.cat", catalog));
            List<CatResourceEntry> entries = new List<CatResourceEntry>();
            List<CatPatchEntry> patchEntries = new List<CatPatchEntry>();
            List<CatResourceEntry> encEntries = new List<CatResourceEntry>();
            byte[] header = null;

            // read in original cat
            using (CatReader reader = new CatReader(new FileStream(fi.FullName, FileMode.Open, FileAccess.Read), fs.CreateDeobfuscator()))
            {
                for (int i = 0; i < reader.ResourceCount; i++)
                    entries.Add(reader.ReadResourceEntry());

                if (ProfilesLibrary.DataVersion == (int)ProfileVersion.MassEffectAndromeda || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa17 || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa18 || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeedPayback || ProfilesLibrary.DataVersion == (int)ProfileVersion.Madden19)
                {
                    for (int i = 0; i < reader.EncryptedCount; i++)
                        encEntries.Add(reader.ReadEncryptedEntry());
                }

                for (int i = 0; i < reader.PatchCount; i++)
                    patchEntries.Add(reader.ReadPatchEntry());

                reader.Position = 0;
                header = reader.ReadBytes(0x22C);
            }

            // write out new modified cat
            using (NativeWriter writer = new NativeWriter(new FileStream(FieldKitBuilder.Output(fi.FullName), FileMode.Create)))
            {
                int numEntries = 0;
                int numPatchEntries = 0;

                MemoryStream ms = new MemoryStream();
                using (NativeWriter tmpWriter = new NativeWriter(ms))
                {
                    // unmodified entries
                    foreach (CatResourceEntry entry in entries)
                    {
                        //if (casDataEntry.Contains(entry.Sha1))
                        //    continue;

                        tmpWriter.Write(entry.Sha1);
                        tmpWriter.Write(entry.Offset);
                        tmpWriter.Write(entry.Size);
                        if (ProfilesLibrary.DataVersion != (int)ProfileVersion.DragonAgeInquisition && ProfilesLibrary.DataVersion != (int)ProfileVersion.Battlefield4 && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeed && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeedRivals)
                            tmpWriter.Write(entry.LogicalOffset);
                        tmpWriter.Write(entry.ArchiveIndex);
                        numEntries++;
                    }

                    int offset = 0, index = 0, currentCasIndex = casEntries.Count > 0 ? casEntries[0] : 1;

                    // new entries
                    foreach (Sha1 sha1 in casDataEntry.EnumerateDataRefs())
                    {
                        if (currentCasIndex != casEntries[index])
                        {
                            offset = 0;
                            currentCasIndex = casEntries[index];
                        }

                        if (ProfilesLibrary.DataVersion == (int)ProfileVersion.DragonAgeInquisition || ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield4 || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeed || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeedRivals)
                            offset += 0x20;

                        ArchiveInfo info = archiveData[sha1];

                        tmpWriter.Write(sha1);
                        tmpWriter.Write(offset);
                        tmpWriter.Write(info.Data.Length);
                        if (ProfilesLibrary.DataVersion != (int)ProfileVersion.DragonAgeInquisition && ProfilesLibrary.DataVersion != (int)ProfileVersion.Battlefield4 && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeed && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeedRivals)
                            tmpWriter.Write(0x00);
                        tmpWriter.Write(casEntries[index++]);

                        offset += info.Data.Length;
                        numEntries++;
                    }

                    if (ProfilesLibrary.DataVersion == (int)ProfileVersion.MassEffectAndromeda || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa17 || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa18 || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeedPayback || ProfilesLibrary.DataVersion == (int)ProfileVersion.Madden19)
                    {
                        // encrypted entries
                        foreach (CatResourceEntry entry in encEntries)
                        {
                            tmpWriter.Write(entry.Sha1);
                            tmpWriter.Write(entry.Offset);
                            tmpWriter.Write(entry.EncryptedSize);
                            tmpWriter.Write(entry.LogicalOffset);
                            tmpWriter.Write(entry.ArchiveIndex);
                            tmpWriter.Write(entry.Unknown);
                            tmpWriter.WriteFixedSizedString(entry.KeyId, entry.KeyId.Length);
                            tmpWriter.Write(entry.UnknownData);
                        }
                    }

                    // unmodified patch entries
                    foreach (CatPatchEntry entry in patchEntries)
                    {
                        //if (casDataEntry.Contains(entry.Sha1))
                        //    continue;

                        tmpWriter.Write(entry.Sha1);
                        tmpWriter.Write(entry.BaseSha1);
                        tmpWriter.Write(entry.DeltaSha1);
                        numPatchEntries++;
                    }

                    // write it to file
                    if (ProfilesLibrary.DataVersion != (int)ProfileVersion.DragonAgeInquisition && ProfilesLibrary.DataVersion != (int)ProfileVersion.Battlefield4 && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeed && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeedRivals)
                        writer.Write(header);
                    writer.WriteFixedSizedString("NyanNyanNyanNyan", 16);
                    if (ProfilesLibrary.DataVersion != (int)ProfileVersion.DragonAgeInquisition && ProfilesLibrary.DataVersion != (int)ProfileVersion.Battlefield4 && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeed && ProfilesLibrary.DataVersion != (int)ProfileVersion.NeedForSpeedRivals)
                    {
                        writer.Write(numEntries);
                        writer.Write(numPatchEntries);
                        if (ProfilesLibrary.DataVersion == (int)ProfileVersion.MassEffectAndromeda || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa17 || ProfilesLibrary.DataVersion == (int)ProfileVersion.Fifa18 || ProfilesLibrary.DataVersion == (int)ProfileVersion.StarWarsBattlefrontII || ProfilesLibrary.DataVersion == (int)ProfileVersion.NeedForSpeedPayback || ProfilesLibrary.DataVersion == (int)ProfileVersion.Madden19 || ProfilesLibrary.DataVersion == (int)ProfileVersion.Battlefield5)
                        {
                            writer.Write(encEntries.Count);
                            writer.Write(0x00);
                            writer.Write(-1);
                            writer.Write(-1);
                        }
                    }
                    writer.Write(ms.ToArray());
                }
            }
        }

        private void CopyFileIfRequired(string source, string dest)
        {
            FileInfo baseFi = new FileInfo(source);
            FileInfo modFi = new FileInfo(dest);
            if (baseFi.Exists)
            {
                // copy file if it doesn't exist, or recently modified
                if (!modFi.Exists || (modFi.Exists && baseFi.LastWriteTimeUtc > modFi.LastWriteTimeUtc || baseFi.Length != modFi.Length))
                    File.Copy(baseFi.FullName, FieldKitBuilder.Output(modFi.FullName), false);
            }
        }
    }
}
