using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace OutfitPresets
{
    internal sealed class Outfit
    {
        public string Name { get; set; }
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
                throw new InvalidDataException("The current character has an invalid profile ID.");
            path = Path.Combine(directory, profileId + ".json");
            Outfits = Read();
        }

        List<Outfit> Read()
        {
            if (!File.Exists(path)) return new List<Outfit>();
            var rows = JsonConvert.DeserializeObject<List<Outfit>>(File.ReadAllText(path));
            if (rows == null || rows.Any(o => o == null || string.IsNullOrWhiteSpace(o.Name)
                    || string.IsNullOrEmpty(o.Top) || string.IsNullOrEmpty(o.Bottom)))
                throw new InvalidDataException("The saved outfit file contains an incomplete preset.");
            return rows;
        }

        public void Save(string name, string top, string bottom)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Enter an outfit name.");
            if (string.IsNullOrEmpty(top) || string.IsNullOrEmpty(bottom))
                throw new InvalidOperationException("Select a top and bottom first.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
            {
                var rows = Read();
                if (rows.Any(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("That name is in use. Choose another name.");
                rows.Add(new Outfit { Name = name, Top = top, Bottom = bottom });
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonConvert.SerializeObject(rows, Formatting.Indented));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                Outfits = rows;
            }
        }
    }
}
