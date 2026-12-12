using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace OutfitManager
{
    internal sealed class Outfit
    {
        public string Name { get; set; }
        internal bool MatchesName(string name) =>
            string.Equals(Name, name?.Trim(), StringComparison.OrdinalIgnoreCase);
        public string Top { get; set; }
        public string Bottom { get; set; }
    }

    internal sealed class OutfitStore
    {
        readonly string path;
        public IReadOnlyList<Outfit> Outfits { get; private set; }

        public OutfitStore(string directory, string profileId)
        {
            if (string.IsNullOrEmpty(profileId) || !profileId.All(char.IsLetterOrDigit))
                throw new InvalidDataException(Strings.Get("The current character has an invalid profile ID."));
            path = Path.Combine(directory, profileId + ".json");
            Outfits = Read();
        }

        List<Outfit> Read()
        {
            if (!File.Exists(path)) return new List<Outfit>();
            var rows = JsonConvert.DeserializeObject<List<Outfit>>(File.ReadAllText(path));
            if (rows == null || rows.Any(o => o == null || string.IsNullOrWhiteSpace(o.Name)
                    || string.IsNullOrEmpty(o.Top) || string.IsNullOrEmpty(o.Bottom)))
                throw new InvalidDataException(Strings.Get("The saved outfit file contains an incomplete preset."));
            return rows;
        }

        public void Save(string name, string top, string bottom) =>
            Change(rows => rows.Add(Validated(rows, name, top, bottom)));

        public void Update(Outfit original, string name, string top, string bottom)
        {
            Change(rows =>
            {
                int index = FindOriginal(rows, original);
                rows[index] = Validated(rows, name, top, bottom, rows[index]);
            });
        }

        public void Delete(Outfit original) => Change(rows => rows.RemoveAt(FindOriginal(rows, original)));

        static int FindOriginal(List<Outfit> rows, Outfit original)
        {
            int index = rows.FindIndex(o => o.Name == original.Name && o.Top == original.Top && o.Bottom == original.Bottom);
            if (index < 0) throw new InvalidOperationException(Strings.Get("This outfit has changed or was deleted. Reopen Overall to refresh it."));
            return index;
        }

        static Outfit Validated(List<Outfit> rows, string name, string top, string bottom, Outfit except = null)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name)) throw new ArgumentException(Strings.Get("Enter an outfit name."));
            if (string.IsNullOrEmpty(top) || string.IsNullOrEmpty(bottom))
                throw new InvalidOperationException(Strings.Get("Select a top and bottom first."));
            if (rows.Any(o => o != except && o.MatchesName(name)))
                throw new ArgumentException(Strings.Get("That name is in use. Choose another name."));
            return new Outfit { Name = name, Top = top, Bottom = bottom };
        }

        void Change(Action<List<Outfit>> edit)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
            {
                var rows = Read();
                edit(rows);
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonConvert.SerializeObject(rows, Formatting.Indented));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                Outfits = rows;
            }
        }
    }
}
