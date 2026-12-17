using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ControlCenter.Tiles;

namespace ControlCenter
{
    public class TileInfo
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public Func<TileBase> Create { get; private set; }

        public TileInfo(string id, string name, Func<TileBase> create)
        {
            Id = id; Name = name; Create = create;
        }
    }

    /// <summary>
    /// Every tile the window knows how to create. To add a new tile: write the UserControl (derive from
    /// TileBase) and add one line here.
    /// </summary>
    public static class TileCatalog
    {
        public static readonly IList<TileInfo> All = new List<TileInfo>
        {
            new TileInfo("brightness", "Brightness",      () => new Brightness()),
            new TileInfo("volume",     "Volume",          () => new Volume()),
            new TileInfo("power",      "Power",           () => new Power()),
            new TileInfo("rotation",   "Screen Rotation", () => new ScreenRotation()),
            new TileInfo("airplane",   "Airplane Mode",   () => new AirplaneMode()),
            new TileInfo("wireless",   "Wi-Fi",           () => new Wireless()),
            new TileInfo("bluetooth",  "Bluetooth",       () => new Bluetooth()),
        };

        /// <summary>Layout used on first run and by "Reset layout".</summary>
        public static IEnumerable<string> DefaultLayout { get { return All.Select(t => t.Id); } }

        public static TileInfo Find(string id)
        {
            return All.FirstOrDefault(t => t.Id == id);
        }
    }

    /// <summary>Remembers which tiles are shown, and in what order, between runs.</summary>
    public static class LayoutStore
    {
        private static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ControlCenter", "layout.txt");
            }
        }

        /// <summary>Saved tile ids, or null if nothing has been saved yet.</summary>
        public static List<string> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                return File.ReadAllLines(FilePath).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static void Save(IEnumerable<string> ids)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, ids.ToArray());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
