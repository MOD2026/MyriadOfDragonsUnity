using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    /// <summary>CR-284: the committed pack receipts, kept in the ACTIVE SLOT (pack_receipts.json, last 200) so a crash between "cards saved" and "wallet entry closed" cannot open the same pack twice: after a restart the receipt id replays the cached result. Not in PlayerProfile (frozen).
    /// Atomic write (temp file, then replace). A missing or corrupt file is ignored. Loaded lazily per slot; ResetMemory forgets the loaded copy (the "second process start" of a test).</summary>
    public static class PackReceiptStore
    {
        public const string FileName = "pack_receipts.json";
        public const int Keep = 200;

        [Serializable] private class Draw { public string cardId; public int rarity; public int kind; public bool pity, floor; }
        [Serializable] private class Row
        {
            public string receiptId, skuId; public bool success; public int error, gemsSpent, gemsBefore, gemsAfter, nPityBefore, nPityAfter, h5Before, h5After, h7Before, h7After, floorRarity;
            public List<Draw> draws = new List<Draw>();
        }
        [Serializable] private class FileData { public List<Row> rows = new List<Row>(); }

        private static FileData _data; private static string _loadedFrom;

        private static string PathFile => ActiveSlotPaths.FileIn(FileName);

        public static void ResetMemory() { _data = null; _loadedFrom = null; }

        private static FileData Data()
        {
            string p = PathFile;
            if (_data != null && _loadedFrom == p) return _data;
            _data = new FileData(); _loadedFrom = p;
            try { if (File.Exists(p)) { var d = JsonUtility.FromJson<FileData>(File.ReadAllText(p)); if (d != null && d.rows != null) _data = d; } }
            catch (Exception) { }
            return _data;
        }

        public static bool TryGet(string receiptId, out PackReceiptResult result)
        {
            result = null;
            if (string.IsNullOrEmpty(receiptId)) return false;
            foreach (Row r in Data().rows)
                if (r.receiptId == receiptId)
                {
                    result = new PackReceiptResult
                    {
                        Success = r.success, Error = (PackReceiptError)r.error, ReceiptId = r.receiptId, SkuId = r.skuId, GemsSpent = r.gemsSpent, GemsBefore = r.gemsBefore, GemsAfter = r.gemsAfter,
                        NormalPityBefore = r.nPityBefore, NormalPityAfter = r.nPityAfter, HighPityBefore5Star = r.h5Before, HighPityAfter5Star = r.h5After, HighPityBefore7Star = r.h7Before, HighPityAfter7Star = r.h7After, FloorTriggeredRarity = r.floorRarity,
                    };
                    foreach (Draw d in r.draws) result.Draws.Add(new ResolvedPackDraw { CardId = d.cardId, Rarity = d.rarity, DrawKind = (PackDrawKind)d.kind, WasPityForced = d.pity, WasFloorReroll = d.floor });
                    return true;
                }
            return false;
        }

        public static void Commit(PackReceiptResult s)
        {
            if (s == null || string.IsNullOrEmpty(s.ReceiptId)) return;
            FileData data = Data();
            data.rows.RemoveAll(x => x.receiptId == s.ReceiptId);
            var r = new Row
            {
                receiptId = s.ReceiptId, skuId = s.SkuId, success = s.Success, error = (int)s.Error, gemsSpent = s.GemsSpent, gemsBefore = s.GemsBefore, gemsAfter = s.GemsAfter,
                nPityBefore = s.NormalPityBefore, nPityAfter = s.NormalPityAfter, h5Before = s.HighPityBefore5Star, h5After = s.HighPityAfter5Star, h7Before = s.HighPityBefore7Star, h7After = s.HighPityAfter7Star, floorRarity = s.FloorTriggeredRarity,
            };
            if (s.Draws != null) foreach (ResolvedPackDraw d in s.Draws) r.draws.Add(new Draw { cardId = d.CardId, rarity = d.Rarity, kind = (int)d.DrawKind, pity = d.WasPityForced, floor = d.WasFloorReroll });
            data.rows.Add(r);
            if (data.rows.Count > Keep) data.rows.RemoveRange(0, data.rows.Count - Keep);
            try
            {
                string p = PathFile; Directory.CreateDirectory(Path.GetDirectoryName(p));
                string tmp = p + ".tmp"; File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
            }
            catch (Exception) { }
        }
    }
}
