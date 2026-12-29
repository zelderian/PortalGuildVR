using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Guild
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 4;
        static readonly int Items = Enum.GetValues(typeof(ItemKind)).Length;

        public int Version = CurrentVersion;
        public int[] Stock = new int[Bundle.Kinds];
        public int[] Tiers = new int[Items];
        public bool Founded;    // the heart of the fort is awake
        public bool Landed;     // the place of the first awakening is chosen
        public Vector3 Landing;
        public int WeaponLevel, Elements, Potions;
        public int Closed, NextId = 1, Goal, GoalProgress, NextStructure = 1;
        public List<Placed> Structures = new List<Placed>();
        public List<Plot> Plots = new List<Plot>();
        public List<Villager> Villagers = new List<Villager>();

        /// <summary>Nothing at all: empty hands, empty bag, a sleeping fort somewhere on the island.</summary>
        public static SaveData NewWorld() => new SaveData().Complete();

        /// <summary>Adds what an older file of the same version does not have yet.</summary>
        public SaveData Complete()
        {
            if (Stock.Length != Bundle.Kinds) Array.Resize(ref Stock, Bundle.Kinds);
            if (Tiers.Length != Items) Array.Resize(ref Tiers, Items);
            while (Plots.Count < Buildings.PlotCount) Plots.Add(default);
            if (Plots[Buildings.ForgePlot].Type != Building.Forge) SetPlot(Buildings.ForgePlot, Building.Forge, 0);
            if (Plots[Buildings.WallsPlot].Type != Building.Walls) SetPlot(Buildings.WallsPlot, Building.Walls, 0);
            return this;
        }

        public void SetPlot(int index, Building type, int level) => Plots[index] = new Plot { Type = type, Level = level, Health = Buildings.Health(level) };
    }

    /// <summary>World of the host on disk.</summary>
    public static class SaveStore
    {
        /// <summary>Tests point this to a temporary file so the real world is never touched.</summary>
        public static string PathOverride;

        // The Windows test copy runs next to the editor on one computer and must not overwrite its world.
        static string FileName =>
            Debug.isDebugBuild && Application.platform == RuntimePlatform.WindowsPlayer ? "settlement-test.json" : "settlement.json";

        static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, FileName);

        public static SaveData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                    if (data != null && data.Version == SaveData.CurrentVersion) return data.Complete();
                    // Older settlements began with everything; the new game begins with nothing. The old file stays next to it.
                    File.Copy(FilePath, $"{FilePath}.old-{data?.Version ?? 0}", true);
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Settlement file is damaged and was set aside: {error.Message}");
                File.Copy(FilePath, FilePath + ".broken", true);
            }
            return SaveData.NewWorld();
        }

        public static void Save(SaveData data)
        {
            // Write next to the file first: a crash must not leave half a save.
            string temporary = FilePath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(temporary, FilePath);
        }
    }
}
