using System;
using System.Collections.Generic;

namespace Revkora.Economy
{
    [Serializable]
    public class LedgerEntry
    {
        public string key;
        public long amount;
        public string reason;
    }

    /// <summary>Append-only integer ledger for non-redeemable Garage Credits. Local sandbox only.</summary>
    public sealed class CreditsLedger
    {
        private readonly List<LedgerEntry> _entries;
        private readonly HashSet<string> _keys = new HashSet<string>();

        public CreditsLedger(List<LedgerEntry> entries)
        {
            _entries = entries ?? throw new ArgumentNullException(nameof(entries));
            foreach (var e in _entries)
            {
                if (!_keys.Add(e.key)) throw new ArgumentException("Duplicate ledger key: " + e.key);
                Balance = checked(Balance + e.amount);
            }
        }

        public long Balance { get; private set; }

        /// <summary>Applies once per key. Returns false for a repeated key or insufficient balance.</summary>
        public bool TryApply(string key, long amount, string reason)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Idempotency key is required.");
            long next = checked(Balance + amount);
            if (next < 0 || !_keys.Add(key)) return false;
            _entries.Add(new LedgerEntry { key = key, amount = amount, reason = reason });
            Balance = next;
            return true;
        }
    }
}
