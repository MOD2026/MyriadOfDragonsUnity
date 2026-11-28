using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace MyriadOfDragons.Purchasing
{
    public enum LedgerState { AwaitingServer, Granted, Rejected, Refunded }

    [Serializable]
    public sealed class LedgerEntry
    {
        public string requestId;
        public string productId;
        public string transactionId;
        public string receipt;
        public string store;
        public int priceUsdCents;
        public string state;
        public string createdUtc;

        public LedgerState State => Enum.TryParse(state, out LedgerState s) ? s : LedgerState.AwaitingServer;
        public DateTime CreatedUtc => DateTime.TryParse(createdUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime d) ? d : DateTime.MinValue;
    }

    [Serializable]
    internal sealed class LedgerFile { public List<LedgerEntry> entries = new List<LedgerEntry>(); }

    /// <summary>The local record of paid transactions (NEW save file purchase_ledger.json; PlayerProfile is frozen). An entry is written BEFORE the receipt is sent to the server and stays AwaitingServer until the
    /// server answers, so a crash or a lost connection never loses a paid purchase: on the next start the service replays every AwaitingServer entry. Granted entries also feed the local rolling-ceiling pre-check.
    /// The path is injectable for tests; writes are atomic (temp file then replace).</summary>
    public sealed class PurchaseLedger
    {
        public const string FileName = "purchase_ledger.json";
        private readonly string _path;
        private LedgerFile _file;

        public PurchaseLedger(string path = null) { _path = path ?? Path.Combine(Application.persistentDataPath, FileName); }

        private LedgerFile File_ { get { if (_file == null) _file = Read(); return _file; } }

        private LedgerFile Read()
        {
            try { return System.IO.File.Exists(_path) ? JsonUtility.FromJson<LedgerFile>(System.IO.File.ReadAllText(_path)) ?? new LedgerFile() : new LedgerFile(); }
            catch (Exception) { return new LedgerFile(); }
        }

        private bool Write()
        {
            try
            {
                string dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = _path + ".tmp";
                System.IO.File.WriteAllText(tmp, JsonUtility.ToJson(_file));
                if (System.IO.File.Exists(_path)) System.IO.File.Delete(_path);
                System.IO.File.Move(tmp, _path);
                return true;
            }
            catch (Exception) { return false; }
        }

        public IReadOnlyList<LedgerEntry> All => File_.entries;

        public LedgerEntry FindByTransaction(string transactionId)
        {
            foreach (LedgerEntry e in File_.entries) if (e.transactionId == transactionId) return e;
            return null;
        }

        /// <summary>Records a paid transaction as awaiting the server. Returns the existing entry when the transaction is already recorded (a duplicate receipt is never a second purchase).</summary>
        public LedgerEntry AddAwaiting(string requestId, StoreTransaction t, int priceUsdCents, DateTime nowUtc)
        {
            LedgerEntry existing = FindByTransaction(t.transactionId);
            if (existing != null) return existing;
            var e = new LedgerEntry { requestId = requestId, productId = t.productId, transactionId = t.transactionId, receipt = t.receipt, store = t.store, priceUsdCents = priceUsdCents, state = LedgerState.AwaitingServer.ToString(), createdUtc = nowUtc.ToString("o", CultureInfo.InvariantCulture) };
            File_.entries.Add(e);
            Write();
            return e;
        }

        public void SetState(LedgerEntry e, LedgerState s) { e.state = s.ToString(); Write(); }

        public List<LedgerEntry> Awaiting()
        {
            var list = new List<LedgerEntry>();
            foreach (LedgerEntry e in File_.entries) if (e.State == LedgerState.AwaitingServer) list.Add(e);
            return list;
        }

        /// <summary>Cents granted in the rolling window ending now (granted entries plus entries still awaiting: they count against the ceiling too).</summary>
        public int SpentInWindow(DateTime nowUtc, int windowDays)
        {
            int cents = 0; DateTime from = nowUtc.AddDays(-windowDays);
            foreach (LedgerEntry e in File_.entries)
                if (e.State != LedgerState.Rejected && e.State != LedgerState.Refunded && e.CreatedUtc >= from) cents += e.priceUsdCents;
            return cents;
        }

        /// <summary>The newest entry for a product in the given states, or null.</summary>
        public LedgerEntry Latest(string productId)
        {
            LedgerEntry best = null;
            foreach (LedgerEntry e in File_.entries) if (e.productId == productId && (best == null || e.CreatedUtc >= best.CreatedUtc)) best = e;
            return best;
        }

        public bool HasGranted(string productId)
        {
            foreach (LedgerEntry e in File_.entries) if (e.productId == productId && e.State == LedgerState.Granted) return true;
            return false;
        }
    }
}
