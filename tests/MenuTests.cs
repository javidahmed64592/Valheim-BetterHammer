using System.Collections.Generic;
using System.IO;
using System.Linq;

using BepInEx;

using BetterHammer.BuildMenu;

using Newtonsoft.Json.Linq;

using Xunit;

using Usage = Piece.UsageTagFlags;

namespace BetterHammer.Tests;

/// <summary>The build menu's rules and saved state. A rule that can't be read logs an error, which fails the test.</summary>
public class MenuTests
{
    private static readonly string Folder = Path.Combine(Paths.ConfigPath, "BetterHammer");

    /// <summary>Written before the rules are first read: the rules are read once and kept.</summary>
    private const string PlayersRules = /*lang=json,strict*/ """
        {
          "Moves": { "wood_test": "transport" },
          "Sections": { "Transport": [ { "Name": "Boats", "Match": "^ship" }, { "Name": "Rest", "Fallback": true }, { "Match": "cart" } ] }
        }
        """;

    static MenuTests()
    {
        _ = Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "build_menu_rules.json"), PlayersRules);
    }

    [Fact]
    public void PiecesGoUnderTheSectionTheirNameMatches()
    {
        Assert.Equal("$betterhammer_section_half_walls", SectionRules.SectionOf(Usage.Wall, "wood_wall_half").Name);
        Assert.Equal("$betterhammer_section_cage_floors", SectionRules.SectionOf(Usage.Floor, "Iron_Floor_2x2").Name);
        Assert.Equal("$betterhammer_section_floors", SectionRules.SectionOf(Usage.Floor, "anything_else").Name);
        Assert.Equal(0, SectionRules.SectionOf(Usage.Floor, "anything_else").Position);
    }

    [Fact]
    public void ThePlayersRulesAddToAndReplaceTheBuiltInOnes()
    {
        Assert.True(SectionRules.TryGetMove("wood_test", out Usage added));
        Assert.Equal(Usage.Transport, added);
        Assert.True(SectionRules.TryGetMove("blackmarble_1x1", out Usage builtIn));
        Assert.Equal(Usage.Wall, builtIn);
        Assert.False(SectionRules.TryGetMove("wood_floor", out _));

        Assert.Equal("Boats", SectionRules.SectionOf(Usage.Transport, "Ship_Raft").Name);
        Assert.Equal("Rest", SectionRules.SectionOf(Usage.Transport, "Cart").Name);
    }

    [Fact]
    public void MaterialsFollowTheBiomesAndUnknownOnesComeLast()
    {
        SectionRules.Biome wood = SectionRules.BiomeOf("Wood");
        SectionRules.Biome stone = SectionRules.BiomeOf("Stone");
        SectionRules.Biome frost = SectionRules.BiomeOf("Frostwood");
        SectionRules.Biome modded = SectionRules.BiomeOf("SomeModsIngot");

        Assert.Equal(("$biome_meadows", 0, 0), (wood.Name, wood.Index, wood.ItemIndex));
        Assert.Equal((0, 1), (stone.Index, stone.ItemIndex));
        Assert.True(frost.Index > wood.Index);
        Assert.True(modded.Index > frost.Index);
        Assert.Equal(modded.Index, SectionRules.BiomeOf(null).Index);
    }

    [Fact]
    public void EveryBuiltInHeaderHasEnglishText()
    {
        IEnumerable<string> tokens = JObject.Parse(Resource("BetterHammer.BuildMenu.DefaultRules.json")).Descendants().OfType<JProperty>()
            .Where(property => property.Name == "Name")
            .Select(property => ((string)property.Value).TrimStart('$'))
            .Where(token => token.StartsWith("betterhammer_", System.StringComparison.Ordinal));

        Assert.Empty(tokens.Except(JObject.Parse(Resource("BetterHammer.Translations.English.json")).Properties().Select(property => property.Name)));
        Assert.NotEmpty(tokens);
    }

    [Fact]
    public void WhatTheMenuRemembersIsSaved()
    {
        MenuState.SetCollapsed("all/Wall", true);
        MenuState.SetCollapsed("all/Floor", true);
        MenuState.SetCollapsed("all/Wall", false);
        MenuState.SetView("ByUsagePieceList", GroupMode.Material, SortMode.Name);
        MenuState.SetFavoriteOrder("Old", ["wood_wall", "wood_floor"]);
        MenuState.RenameFavoriteOrder("Old", "New");
        Assert.True(MenuState.ToggleHidden("wood_pole"));

        JObject saved = JObject.Parse(File.ReadAllText(Path.Combine(Folder, "build_menu.json")));

        Assert.Equal(["all/Floor"], saved["Collapsed"].Values<string>());
        Assert.Equal("Material", (string)saved["Views"]["ByUsagePieceList"]["Group"]);
        Assert.Equal(["wood_wall", "wood_floor"], saved["FavoriteOrder"]["New"].Values<string>());
        Assert.Null(saved["FavoriteOrder"]["Old"]);
        Assert.Equal(["wood_pole"], saved["Hidden"].Values<string>());
        Assert.False(MenuState.ToggleHidden("wood_pole"));
        Assert.False(MenuState.AnyHidden());
    }

    [Fact]
    public void SortingByWhatATabIsGroupedByFallsBackToTheDefault()
    {
        MenuState.SetView("Grouped", GroupMode.Station, SortMode.Station);

        Assert.Equal(GroupMode.Station, MenuState.GroupOf("Grouped"));
        Assert.Equal(SortMode.Default, MenuState.SortOf("Grouped"));
        Assert.Equal((GroupMode.Type, SortMode.Default), (MenuState.GroupOf("New tab"), MenuState.SortOf("New tab")));
        Assert.Equal([SortMode.Default, SortMode.Name, SortMode.Material], MenuView.SortOptions(GroupMode.Station));
    }

    [Theory]
    [InlineData("@better", true)]
    [InlineData("#walls", true)]
    [InlineData("$iron", true)]
    [InlineData("@", false)]
    [InlineData("iron", false)]
    [InlineData("", false)]
    public void ASearchPrefixNeedsSomethingAfterIt(string term, bool prefixed)
    {
        Assert.Equal(prefixed, MenuSearch.HasPrefix(term));
    }

    private static string Resource(string name)
    {
        using StreamReader reader = new(typeof(MenuState).Assembly.GetManifestResourceStream(name));
        return reader.ReadToEnd();
    }
}
