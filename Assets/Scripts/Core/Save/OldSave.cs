using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Copies the single save from before the 3 files (it was in PlayerPrefs) into file 1. Runs once per computer or browser.
// The old save is only read, never erased. NEW keys do not go here: they never existed in the old save.
public static class OldSave
{
    private static readonly string[] HubLocks = { "Fire", "Earth", "Air", "Water", "Core" };

    // the Ids of the HubRaceData assets
    private static readonly string[] Races = { "FIRE", "EARTH", "AIR", "WATER" };

    // the ids of the SkinCatalog
    private static readonly string[] Skins =
    {
        "stock", "wireframe", "synthwave", "circuit", "glitch", "galaxy", "SnowGlobe", "Christmas", "Snow", "SnowMan",
        "carbon", "copper", "gold", "mercury", "bismuth", "uranium", "eka"
    };

    public static void CopyInto(Dictionary<string, int> ints, Dictionary<string, float> floats, Dictionary<string, string> texts)
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string scene = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));

            Float(floats, "BestTime_" + scene);

            Int(ints, "Stars_" + scene);
            Int(ints, "CutsceneSeen_" + scene);

            for (int id = 0; id < 10; id++) Int(ints, "Diamond_" + scene + "_" + id);
            for (int id = 0; id <= NoteLibrary.NoteCount; id++) Int(ints, "Atom_" + scene + "_" + id);   // the race atoms of the hub go past 9
        }

        for (int note = 1; note <= NoteLibrary.NoteCount; note++) Int(ints, "Note_" + note);
        foreach (string id in Races) Float(floats, "BestTime_RACE_" + id);
        foreach (string id in HubLocks) Int(ints, "HubOpen_" + id);
        foreach (string id in Skins) Int(ints, "Shop_Owned_" + id);
        foreach (PowerUpType element in Enum.GetValues(typeof(PowerUpType))) Int(ints, "PowerCard_" + element);

        foreach (SkinCatalog.CurrencyType currency in Enum.GetValues(typeof(SkinCatalog.CurrencyType)))
        {
            Int(ints, "Shop_Spent_" + currency);
            Int(ints, "Shop_TestBonus_" + currency);
        }

        Int(ints, "Unlocked_Powers");
        Int(ints, "Unlocked_Electricity");
        Int(ints, "Save_Started");

        Text(texts, "Shop_Equipped");
        Text(texts, "TrailerTools_SavePhoto");   // a recording that was cut: the save comes back at the next one
    }

    private static void Int(Dictionary<string, int> ints, string key)
    {
        if (PlayerPrefs.HasKey(key)) ints[key] = PlayerPrefs.GetInt(key);
    }

    private static void Float(Dictionary<string, float> floats, string key)
    {
        if (PlayerPrefs.HasKey(key)) floats[key] = PlayerPrefs.GetFloat(key);
    }

    private static void Text(Dictionary<string, string> texts, string key)
    {
        if (PlayerPrefs.HasKey(key)) texts[key] = PlayerPrefs.GetString(key);
    }
}
