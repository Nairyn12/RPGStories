using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Game.RPG;
using Ink.UnityIntegration;
using UnityEditor;
using UnityEngine;

[assembly: InternalsVisibleTo("Game.RPG.Tests.EditMode")]

public class DialogueValidationResult
{
    public readonly List<string> Errors = new();
    public readonly List<string> Warnings = new();
    public bool IsValid => Errors.Count == 0;

    public override string ToString()
    {
        if (IsValid && Warnings.Count == 0) return "Диалоги в порядке: ошибок нет.";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Проверка диалогов: ошибок {Errors.Count}, предупреждений {Warnings.Count}.");
        foreach (var error in Errors) sb.AppendLine("ERROR: " + error);
        foreach (var warning in Warnings) sb.AppendLine("WARN: " + warning);
        return sb.ToString();
    }
}

/// <summary>Проверяет Ink-файлы: externals, команды, ID квестов/предметов/фракций.</summary>
public static class DialogueValidator
{
    private const string InkFolder = "Assets/Dialogue/Ink";
    private const string QuestCatalogPath = "Assets/Scripts/RPG/Quests/QuestCatalog.asset";

    private static readonly Regex ExternalRegex =
        new(@"^\s*EXTERNAL\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.Compiled);

    private static readonly Regex TagRegex =
        new(@"#\s*([^\s#]+)", RegexOptions.Compiled);

    [MenuItem("Tools/RPG/Validate Dialogues")]
    public static void ValidateMenu()
    {
        var result = ValidateAll();
        if (result.IsValid)
            Debug.Log("[DialogueValidator] " + result);
        else
            Debug.LogError("[DialogueValidator] " + result);
    }

    public static DialogueValidationResult ValidateAll()
    {
        var result = new DialogueValidationResult();
        if (!Directory.Exists(InkFolder))
        {
            result.Warnings.Add($"Папка {InkFolder} не найдена.");
            return result;
        }

        var allowedExternals = new HashSet<string>(DialogueApi.ExternalFunctions, StringComparer.Ordinal);
        var allowedCommands = new HashSet<string>(DialogueApi.BuiltInCommands, StringComparer.OrdinalIgnoreCase);
        var questIds = LoadQuestIds();
        var itemIds = LoadItemIds();
        var factionIds = LoadFactionIds();

        foreach (string file in Directory.GetFiles(InkFolder, "*.ink", SearchOption.AllDirectories))
        {
            string assetPath = file.Replace('\\', '/');
            ValidateFile(assetPath, allowedExternals, allowedCommands, questIds, itemIds, factionIds, result);
        }

        return result;
    }

    private static void ValidateFile(string assetPath, HashSet<string> allowedExternals,
        HashSet<string> allowedCommands, HashSet<string> questIds, HashSet<string> itemIds,
        HashSet<string> factionIds, DialogueValidationResult result)
    {
        var inkFile = AssetDatabase.LoadAssetAtPath<InkFile>(assetPath);
        if (inkFile == null)
        {
            result.Errors.Add($"{assetPath}: не удалось загрузить InkFile.");
            return;
        }

        foreach (var error in inkFile.errors)
            result.Errors.Add($"{assetPath}:{error.lineNumber}: {error.content}");
        foreach (var warning in inkFile.warnings)
            result.Warnings.Add($"{assetPath}:{warning.lineNumber}: {warning.content}");
        if (inkFile.isCompiled == false && inkFile.errors.Count == 0)
            result.Errors.Add($"{assetPath}: Ink-файл не скомпилирован.");

        string[] lines = File.ReadAllLines(assetPath);
        var declaredExternals = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 1;
            string line = lines[i];
            string trimmed = line.Trim();
            if (trimmed.StartsWith("//", StringComparison.Ordinal)) continue;

            var externalMatch = ExternalRegex.Match(line);
            if (externalMatch.Success)
            {
                string name = externalMatch.Groups[1].Value;
                if (!allowedExternals.Contains(name))
                    result.Errors.Add($"{assetPath}:{lineNumber}: неизвестная EXTERNAL-функция '{name}'.");
                else
                    declaredExternals.Add(name);
                continue;
            }

            foreach (Match tagMatch in TagRegex.Matches(line))
            {
                string tag = tagMatch.Groups[1].Value.Trim();
                ValidateTag(assetPath, lineNumber, tag, allowedCommands, questIds, itemIds, factionIds, result);
            }
        }

        foreach (string externalName in allowedExternals)
        {
            bool called = lines.Any(l =>
                !l.TrimStart().StartsWith("EXTERNAL", StringComparison.Ordinal) &&
                Regex.IsMatch(l, $@"\b{Regex.Escape(externalName)}\s*\("));
            if (called && !declaredExternals.Contains(externalName))
                result.Errors.Add($"{assetPath}: функция '{externalName}' вызывается, но не объявлена через EXTERNAL.");
        }
    }

    internal static void ValidateTag(string assetPath, int lineNumber, string tag,
        HashSet<string> allowedCommands, HashSet<string> questIds, HashSet<string> itemIds,
        HashSet<string> factionIds, DialogueValidationResult result)
    {
        string[] parts = tag.Split(':');
        string command = parts[0].Trim();
        if (!allowedCommands.Contains(command))
        {
            result.Errors.Add($"{assetPath}:{lineNumber}: неизвестная команда '{command}'.");
            return;
        }

        string[] args = parts.Skip(1).Select(a => a.Trim()).ToArray();
        string where = $"{assetPath}:{lineNumber}";

        switch (command.ToLowerInvariant())
        {
            case "start_quest":
            case "turn_in_quest":
            case "fail_quest":
            case "abandon_quest":
                if (!CheckArgCount(where, command, args, 1, result)) return;
                if (!questIds.Contains(args[0]))
                    result.Errors.Add($"{where}: квест '{args[0]}' не найден в QuestCatalog.");
                break;

            case "complete_quest":
                if (args.Length < 1 || args.Length > 2)
                {
                    result.Errors.Add($"{where}: команда 'complete_quest' ждёт 1 или 2 аргумента, получено {args.Length}.");
                    return;
                }
                if (!questIds.Contains(args[0]))
                    result.Errors.Add($"{where}: квест '{args[0]}' не найден в QuestCatalog.");
                if (args.Length == 2 && string.IsNullOrWhiteSpace(args[1]))
                    result.Errors.Add($"{where}: пустой ID исхода квеста.");
                break;

            case "report_event":
            case "report_location":
                if (!CheckArgCount(where, command, args, 1, result)) return;
                if (string.IsNullOrWhiteSpace(args[0]))
                    result.Errors.Add($"{where}: пустой ID события/локации.");
                break;

            case "report_talk":
                if (!CheckArgCount(where, command, args, 2, result)) return;
                if (string.IsNullOrWhiteSpace(args[0]) || string.IsNullOrWhiteSpace(args[1]))
                    result.Errors.Add($"{where}: report_talk требует NPC ID и тему разговора.");
                break;

            case "report_interact":
                if (args.Length < 1 || args.Length > 2)
                {
                    result.Errors.Add($"{where}: команда 'report_interact' ждёт 1 или 2 аргумента, получено {args.Length}.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(args[0]))
                    result.Errors.Add($"{where}: пустой ID объекта взаимодействия.");
                break;

            case "give_item":
            case "take_item":
                if (!CheckArgCount(where, command, args, 2, result)) return;
                if (!itemIds.Contains(args[0]))
                    result.Errors.Add($"{where}: предмет '{args[0]}' не найден.");
                if (!int.TryParse(args[1], out int amount) || amount <= 0)
                    result.Errors.Add($"{where}: количество '{args[1]}' должно быть положительным числом.");
                break;

            case "modify_reputation":
                if (!CheckArgCount(where, command, args, 2, result)) return;
                if (!factionIds.Contains(args[0]))
                    result.Errors.Add($"{where}: фракция '{args[0]}' не найдена.");
                if (!int.TryParse(args[1], out _))
                    result.Errors.Add($"{where}: изменение репутации '{args[1]}' не число.");
                break;

            case "set_flag":
            case "clear_flag":
                if (!CheckArgCount(where, command, args, 1, result)) return;
                if (string.IsNullOrWhiteSpace(args[0]))
                    result.Errors.Add($"{where}: пустой ID флага.");
                break;

            case "start_trade":
            case "end_dialogue":
                if (!CheckArgCount(where, command, args, 0, result)) return;
                break;
        }
    }

    private static bool CheckArgCount(string where, string command, string[] args, int expected,
        DialogueValidationResult result)
    {
        if (args.Length == expected) return true;
        result.Errors.Add($"{where}: команда '{command}' ждёт аргументов {expected}, получено {args.Length}.");
        return false;
    }

    private static HashSet<string> LoadQuestIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalogSO>(QuestCatalogPath);
        if (catalog == null) return ids;
        foreach (var quest in catalog.Quests)
        {
            if (quest != null && !string.IsNullOrWhiteSpace(quest.QuestId))
                ids.Add(quest.QuestId);
        }
        return ids;
    }

    private static HashSet<string> LoadItemIds()
    {
        return new HashSet<string>(
            Resources.LoadAll<ItemDataSO>("Items")
                .Where(i => i != null && !string.IsNullOrWhiteSpace(i.ItemId))
                .Select(i => i.ItemId),
            StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> LoadFactionIds()
    {
        return new HashSet<string>(
            Resources.LoadAll<FactionDataSO>("Factions")
                .Where(f => f != null && !string.IsNullOrWhiteSpace(f.FactionId))
                .Select(f => f.FactionId),
            StringComparer.OrdinalIgnoreCase);
    }
}
