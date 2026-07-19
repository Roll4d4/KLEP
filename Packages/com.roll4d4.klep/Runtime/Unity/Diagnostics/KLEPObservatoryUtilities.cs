using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using Roll4d4.Klep.Core;

namespace Roll4d4.Klep.Unity.Diagnostics
{
    /// <summary>
    /// Small deterministic bounded store used only for diagnostic evidence.
    /// Eviction is oldest-first and returned snapshots cannot mutate the store.
    /// </summary>
    public sealed class KLEPObservatoryBoundedHistory<T>
        where T : class
    {
        private readonly List<T> values = new List<T>();

        public int Count => values.Count;

        public void Append(T value, int capacity)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (capacity < 1 || capacity > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            while (values.Count >= capacity)
            {
                values.RemoveAt(0);
            }

            values.Add(value);
        }

        public IReadOnlyList<T> GetSnapshot()
        {
            return new ReadOnlyCollection<T>(new List<T>(values));
        }
    }

    /// <summary>
    /// Culture-independent presentation primitives shared by the Editor and
    /// headless diagnostics tests. These functions format stored evidence only.
    /// </summary>
    public static class KLEPObservatoryText
    {
        public static bool Matches(string search, params string[] values)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            if (values == null)
            {
                return false;
            }

            foreach (string value in values)
            {
                if (!string.IsNullOrEmpty(value) &&
                    value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static string FormatFloat(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static string FormatPayload(KLEPKeyPayload payload)
        {
            if (payload == null || payload.Count == 0)
            {
                return "{}";
            }

            var text = new StringBuilder("{");
            for (int index = 0; index < payload.Fields.Count; index++)
            {
                if (index > 0)
                {
                    text.Append(", ");
                }

                KLEPKeyField field = payload.Fields[index];
                text.Append(field.Name).Append('=').Append(field.Value)
                    .Append(':').Append(field.Value.Kind);
            }

            return text.Append('}').ToString();
        }
    }
}
