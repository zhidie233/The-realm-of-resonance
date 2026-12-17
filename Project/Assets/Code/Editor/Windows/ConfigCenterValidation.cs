using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Resonance.Combat;
using Resonance.Core;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Resonance.Editor
{
    internal static class ConfigCenterValidation
    {
        internal readonly struct Issue
        {
            internal readonly string Path;
            internal readonly string Message;

            internal Issue(string path, string message)
            {
                Path = path;
                Message = message;
            }
        }

        private static readonly Regex SensitiveField = new Regex(
            @"^\s*(?:-\s*)?(?<field>(?:m_)?(?:Password|Passphrase|AppKey|ApiKey|AccessToken|ClientSecret|SessionTicket)):\s*(?<value>\S.*?)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static List<Issue> Scan()
        {
            var issues = new List<Issue>();
            var configuration = ProjectConfigRoot.Instance;
            if (configuration == null)
            {
                issues.Add(new Issue("Assets/Config/ProjectConfigRoot.asset", "找不到项目主配置资产。"));
            }
            else
            {
                ValidateRoot(configuration, issues);
                ValidateWeapons(configuration.weapons, issues);
            }
            FindPlaintextCredentials(issues);
            return issues;
        }

        private static void ValidateRoot(ProjectConfigRoot configuration, List<Issue> issues)
        {
            string path = AssetDatabase.GetAssetPath(configuration);
            var data = new SerializedObject(configuration);
            foreach (var field in new[] { "rules", "weapons", "arenas", "factions", "resonance", "inputBindings", "matchContent" })
            {
                if (data.FindProperty(field).objectReferenceValue == null)
                    issues.Add(new Issue(path, $"项目配置缺少 {field} 引用。"));
            }

            var content = configuration.matchContent;
            if (content != null)
            {
                path = AssetDatabase.GetAssetPath(content);
                ValidateReference(content.HudPrefab, nameof(content.HudPrefab), path, issues, includedInPlayer: true);
                foreach (var prefab in content.Select(null, null))
                    ValidateReference(prefab, prefab?.AssetGUID, path, issues, includedInPlayer: true);
                foreach (var rule in content.Configurations)
                    ValidateReference(rule, rule?.AssetGUID, path, issues, includedInPlayer: true);
            }

            var groundFire = configuration.groundFireConfig;
            if (groundFire != null)
                ValidateReference(groundFire.fireVisualReference, nameof(groundFire.fireVisualReference),
                    AssetDatabase.GetAssetPath(groundFire), issues, includedInPlayer: true);

            var roster = configuration.factions;
            if (roster == null) return;
            path = AssetDatabase.GetAssetPath(roster);
            ValidateReference(roster.Team1PlayerPrefab, nameof(roster.Team1PlayerPrefab), path, issues);
            ValidateReference(roster.Team2PlayerPrefab, nameof(roster.Team2PlayerPrefab), path, issues);
            ValidateReference(roster.BotTeam1, nameof(roster.BotTeam1), path, issues);
            ValidateReference(roster.BotTeam2, nameof(roster.BotTeam2), path, issues);
            ValidateReference(roster.BotTeam3, nameof(roster.BotTeam3), path, issues);
        }

        private static void ValidateReference(AssetReference reference, string field,
            string path, List<Issue> issues, bool includedInPlayer = false)
        {
            if (reference == null || !reference.RuntimeKeyIsValid() || reference.editorAsset == null)
            {
                issues.Add(new Issue(path, $"{field ?? "对局资源"} 缺少资产引用。"));
                return;
            }
            if (!includedInPlayer) return;

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var entry = settings?.FindAssetEntry(reference.AssetGUID, includeImplicit: true);
            var schema = entry?.parentGroup.GetSchema<BundledAssetGroupSchema>();
            if (schema == null || !schema.IncludeInBuild)
                issues.Add(new Issue(path, $"{field} 所在的 Addressables 组未纳入发布构建。"));
        }

        private static void ValidateWeapons(WeaponCatalogConfig catalog, List<Issue> issues)
        {
            if (catalog == null) return;
            var path = AssetDatabase.GetAssetPath(catalog);
            var pickupIds = new Dictionary<int, int>();
            for (int index = 0; index < catalog.WeaponTable.Count; index++)
            {
                var weapon = catalog.WeaponTable[index];
                if (weapon == null)
                {
                    issues.Add(new Issue(path, $"武器编号 {index} 缺少配置。"));
                    continue;
                }
                var definition = weapon.Definition;
                if (definition != null && (definition.ProjectileVisual?.RuntimeKeyIsValid() == true ||
                    definition.Ballistics == WeaponBallisticsType.Throwable || definition.Ballistics == WeaponBallisticsType.Custom))
                    ValidateReference(definition.ProjectileVisual, nameof(definition.ProjectileVisual),
                        AssetDatabase.GetAssetPath(definition), issues, includedInPlayer: true);

                var pickup = weapon.WorldPrefabReference?.editorAsset is GameObject prefab
                    ? prefab.GetComponent<FirearmPickUp>()
                    : weapon.WorldPrefab as FirearmPickUp;
                if (pickup == null)
                {
                    if (weapon.Active)
                        issues.Add(new Issue(path, $"武器编号 {index} 缺少拾取预制体。"));
                    continue;
                }
                int id = pickup.WeaponID;
                if (id != index)
                    issues.Add(new Issue(AssetDatabase.GetAssetPath(pickup), $"武器条目 {index} 的拾取预制体使用编号 {id}。"));
                if (pickupIds.TryGetValue(id, out var previous))
                    issues.Add(new Issue(path, $"武器条目 {previous} 和 {index} 重复使用拾取编号 {id}。"));
                else
                    pickupIds[id] = index;
            }
        }

        private static void FindPlaintextCredentials(List<Issue> issues)
        {
            foreach (var path in Directory.EnumerateFiles("Assets/Config", "*.asset", SearchOption.AllDirectories))
            {
                foreach (var line in File.ReadLines(path))
                {
                    var match = SensitiveField.Match(line);
                    if (!match.Success) continue;
                    var value = match.Groups["value"].Value.Trim();
                    if (value == "null" || value == "~" || value == "\"\"" || value == "''") continue;
                    issues.Add(new Issue(path.Replace('\\', '/'), $"配置字段 {match.Groups["field"].Value} 含有明文。"));
                }
            }
        }
    }
}
