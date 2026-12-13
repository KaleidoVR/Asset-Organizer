// KaleidoVR Asset Organizer
// Created by KaleidoVR - https://kalivr.com
// Copyright (c) 2026 KaleidoVR. All rights reserved.
// Compatible with Unity 2022.3.22f1 through Unity 6 (6000.x)
// VRChat SDK3 Avatars optional (Auto-Link FX & Menu)
// Uses 2022.3 LTS AssetDatabase/PrefabUtility APIs only (no 2023+/Unity 6-only types)

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;

namespace KaleidoVR.EditorTools
{
    public class KaleidoAssetOrganizer : EditorWindow
    {
        // Each digit rolls 0-9. After 1.0.9 comes 1.1.0; after 1.9.9 comes 2.0.0.
        public static readonly string VERSION = "1.2.12";
        public static string ReleaseName { get { return "Asset Organizer " + VERSION; } }
        public const string LOGO_FILE_NAME = "Kali_Logo.png";
        public const string FALLBACK_ICON_PATH = "Assets/KaleidoVR/Editor/Icons/Kali_Logo.png";

        // Resolved from this script's own location, so the tool folder can be renamed or moved.
        public static string ICON_PATH { get { return ResolveIconPath(); } }

        private static string cachedIconPath;

        private Texture2D headerIcon;

        public string outputDirectory = "Assets/KaleidoVR/Models/Test";
        public const string SAMPLE_SCENE_NAME = "Name your Scene here";
        public const string SAMPLE_PREFAB_NAME = "Name your Prefab here";
        public string sceneName = SAMPLE_SCENE_NAME;
        public string prefabName = SAMPLE_PREFAB_NAME;
        public bool renameOldAndNewObjects = false;

        public bool autoParsePoiyomi = true;
        public bool autoSetupVRCDescriptor = true;

        public List<UnityEngine.Object> objectsToOrganize = new List<UnityEngine.Object>();
        public List<UnityEngine.Object> ignoreList = new List<UnityEngine.Object>();

        public Dictionary<string, string> organizeOptions = new Dictionary<string, string>()
        {
            {"GameObject", "Copy"},
            {"Texture2D", "Copy"},
            {"Cubemap", "Copy"},
            {"Material", "Copy"},
            {"VRCExpressionParameters", "Copy"},
            {"VRCExpressionsMenu", "Copy"},
            {"BlendTree", "Copy"},
            {"AnimationClip", "Copy"},
            {"AnimatorOverrideController", "Copy"},
            {"AnimatorController", "Copy"},
            {"RuntimeAnimatorController", "Copy"},
            {"AvatarMask", "Copy"},
            {"AudioClip", "Copy"},
            {"Shader", "Ignore"},
            {"MonoScript", "Ignore"},
            {"DefaultAsset", "Ignore"}
        };

        public int uiTab = 0;
        public bool folderSettingsForThisOutput = false;
        public Vector2 settingsScroll;
        public float organizeFitHeight;
        float settingsTabsBottom = 180f;
        public KaleidoOrganizerFolderLayout folderLayout = KaleidoOrganizerFolderLayout.CreateDefault();

        [MenuItem("KaleidoVR/Asset Organizer", false, 100)]
        public static void ShowWindow()
        {
            KaleidoAssetOrganizer window = FindExistingWindow();
            bool created = window == null;
            if (created)
                window = CreateInstance<KaleidoAssetOrganizer>();

            window.titleContent = new GUIContent(ReleaseName);
            window.InitializeLocalLogo();
            window.LoadEditorPreferences();
            if (created)
            {
                float height = window.OrganizeDefaultHeight();
                window.position = window.MakeCenteredRect(500f, height);
                window.ApplyTabWindowLimits(true);
            }
            FreezeNativeDisplay(true);
            window.Show();
            window.ApplyNativeBackgroundColor();
            FreezeNativeDisplay(false);
            window.Focus();
        }

        static KaleidoAssetOrganizer FindExistingWindow()
        {
            KaleidoAssetOrganizer[] windows = Resources.FindObjectsOfTypeAll<KaleidoAssetOrganizer>();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null) return windows[i];
            }
            return null;
        }

        private void OnEnable()
        {
            titleContent = new GUIContent(ReleaseName);
            InitializeLocalLogo();
            LoadEditorPreferences(); // Fallback reload pass when the assembly compilation changes
            ApplyTabWindowLimits(false);
        }

        void CreateGUI()
        {
            Color bg = WindowBackgroundColor();
            rootVisualElement.style.backgroundColor = bg;
            rootVisualElement.style.flexGrow = 1f;
            IMGUIContainer imgui = new IMGUIContainer(DrawWindowGUI);
            imgui.style.flexGrow = 1f;
            imgui.style.backgroundColor = bg;
            imgui.StretchToParentSize();
            rootVisualElement.Add(imgui);
            ApplyNativeBackgroundColor();
        }

        static Color WindowBackgroundColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.22f, 0.22f, 0.22f, 1f)
                : new Color(0.76f, 0.76f, 0.76f, 1f);
        }

        static Color NativeWindowBackgroundColor()
        {
            return EditorGUIUtility.isProSkin
                ? new Color(0.098f, 0.098f, 0.098f, 1f)
                : new Color(0.541f, 0.541f, 0.541f, 1f);
        }

        static void FreezeNativeDisplay(bool freeze)
        {
            try
            {
                Type containerType = typeof(EditorWindow).Assembly.GetType("UnityEditor.ContainerWindow");
                MethodInfo freezeMethod = containerType != null
                    ? containerType.GetMethod("SetFreezeDisplay", BindingFlags.Public | BindingFlags.Static)
                    : null;
                if (freezeMethod != null)
                    freezeMethod.Invoke(null, new object[] { freeze });
            }
            catch (Exception)
            {
            }
        }

        void ApplyNativeBackgroundColor()
        {
            try
            {
                FieldInfo parentField = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic);
                object parent = parentField != null ? parentField.GetValue(this) : null;
                if (parent == null) return;

                PropertyInfo windowProp = parent.GetType().GetProperty("window", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
                object container = windowProp != null ? windowProp.GetValue(parent, null) : null;
                if (container != null)
                {
                    MethodInfo setBg = container.GetType().GetMethod("SetBackgroundColor", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (setBg != null)
                        setBg.Invoke(container, new object[] { NativeWindowBackgroundColor() });
                }

                MethodInfo repaintNow = parent.GetType().GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (repaintNow != null)
                    repaintNow.Invoke(parent, null);
            }
            catch (Exception)
            {
            }
        }

        private void InitializeLocalLogo()
        {
            cachedIconPath = null;
            headerIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(ICON_PATH);
            KaleidoAssetOrganizerUI.WarmLogoTrim(headerIcon);
        }

        // Locates this script in the project so Icons/ is found relative to it instead of a fixed folder name
        public static string GetToolEditorFolder()
        {
            foreach (string guid in AssetDatabase.FindAssets("KaleidoAssetOrganizer t:MonoScript"))
            {
                string scriptPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                if (scriptPath.EndsWith("/KaleidoAssetOrganizer.cs", StringComparison.OrdinalIgnoreCase))
                {
                    return scriptPath.Substring(0, scriptPath.LastIndexOf('/'));
                }
            }
            return null;
        }

        private static string ResolveIconPath()
        {
            if (!string.IsNullOrEmpty(cachedIconPath)) return cachedIconPath;

            string editorFolder = GetToolEditorFolder();
            if (!string.IsNullOrEmpty(editorFolder))
            {
                string relativeIcon = editorFolder + "/Icons/" + LOGO_FILE_NAME;
                if (AssetDatabase.LoadMainAssetAtPath(relativeIcon) != null)
                {
                    cachedIconPath = relativeIcon;
                    return cachedIconPath;
                }
            }

            // Last resort: the logo may have been placed anywhere in the project
            string logoName = Path.GetFileNameWithoutExtension(LOGO_FILE_NAME);
            foreach (string guid in AssetDatabase.FindAssets(logoName + " t:Texture2D"))
            {
                string foundPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                if (foundPath.EndsWith("/" + LOGO_FILE_NAME, StringComparison.OrdinalIgnoreCase))
                {
                    cachedIconPath = foundPath;
                    return cachedIconPath;
                }
            }

            cachedIconPath = !string.IsNullOrEmpty(editorFolder) ? editorFolder + "/Icons/" + LOGO_FILE_NAME : FALLBACK_ICON_PATH;
            return cachedIconPath;
        }

        // Internal engine caching tracker pass to recover data keys from your hard disk environment
        private void LoadEditorPreferences()
        {
            if (EditorPrefs.HasKey("KVR_OutputDir"))
            {
                outputDirectory = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(EditorPrefs.GetString("KVR_OutputDir"));
            }
            if (EditorPrefs.HasKey("KVR_SceneName")) sceneName = EditorPrefs.GetString("KVR_SceneName");
            if (EditorPrefs.HasKey("KVR_PrefabName")) prefabName = EditorPrefs.GetString("KVR_PrefabName");
            if (KaleidoAssetOrganizerUI.IsSampleSceneName(sceneName)) sceneName = SAMPLE_SCENE_NAME;
            if (KaleidoAssetOrganizerUI.IsSamplePrefabName(prefabName)) prefabName = SAMPLE_PREFAB_NAME;
            renameOldAndNewObjects = false;
            if (EditorPrefs.HasKey("KVR_RenameOldNewV2")) renameOldAndNewObjects = EditorPrefs.GetBool("KVR_RenameOldNewV2");
            if (EditorPrefs.HasKey("KVR_UITab")) uiTab = EditorPrefs.GetInt("KVR_UITab");
            if (EditorPrefs.HasKey("KVR_Fold_ThisOutput")) folderSettingsForThisOutput = EditorPrefs.GetBool("KVR_Fold_ThisOutput");
            autoParsePoiyomi = true;
            autoSetupVRCDescriptor = true;

            // Loop through options keys matrix to load each specific Export dropdown action choice state
            List<string> keys = new List<string>(organizeOptions.Keys);
            foreach (string key in keys)
            {
                string prefKey = "KVR_Opt_" + key;
                if (EditorPrefs.HasKey(prefKey))
                {
                    organizeOptions[key] = EditorPrefs.GetString(prefKey);
                }
            }

            if (EditorPrefs.HasKey("KVR_OrganizeFitHeight"))
                organizeFitHeight = EditorPrefs.GetFloat("KVR_OrganizeFitHeight");

            if (folderLayout == null) folderLayout = KaleidoOrganizerFolderLayout.CreateDefault();
            folderLayout.Load(outputDirectory, folderSettingsForThisOutput);
        }

        // Saves selection states down to preferences instantly when values change
        public void SaveEditorPreferences()
        {
            EditorPrefs.SetString("KVR_OutputDir", outputDirectory);
            EditorPrefs.SetString("KVR_SceneName", sceneName);
            EditorPrefs.SetString("KVR_PrefabName", prefabName);
            EditorPrefs.SetBool("KVR_RenameOldNewV2", renameOldAndNewObjects);
            EditorPrefs.SetInt("KVR_UITab", uiTab);
            EditorPrefs.SetBool("KVR_Fold_ThisOutput", folderSettingsForThisOutput);
            if (organizeFitHeight > 0f)
                EditorPrefs.SetFloat("KVR_OrganizeFitHeight", organizeFitHeight);

            foreach (KeyValuePair<string, string> kvp in organizeOptions)
            {
                EditorPrefs.SetString("KVR_Opt_" + kvp.Key, kvp.Value);
            }

            if (folderLayout == null) folderLayout = KaleidoOrganizerFolderLayout.CreateDefault();
            folderLayout.Save(outputDirectory, folderSettingsForThisOutput);
        }

        private void DrawWindowGUI()
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(0f, 0f, position.width, position.height), WindowBackgroundColor());

            EditorGUI.BeginChangeCheck(); // Watch the UI canvas frame window layout inputs for adjustments
            string outputBefore = outputDirectory;

            KaleidoAssetOrganizerUI.DrawHeader(this, headerIcon);
            KaleidoAssetOrganizerUI.DrawTabs(this);
            if (uiTab == 1)
            {
                const float FooterBlock = 96f;
                if (Event.current.type == EventType.Repaint)
                    settingsTabsBottom = GUILayoutUtility.GetLastRect().yMax;
                float used = settingsTabsBottom > 1f ? settingsTabsBottom : 180f;
                float scrollH = Mathf.Max(120f, position.height - used - FooterBlock);
                settingsScroll = EditorGUILayout.BeginScrollView(settingsScroll, GUILayout.Height(scrollH));
                KaleidoAssetOrganizerUI.DrawFolderSettingsBeta(this);
                EditorGUILayout.EndScrollView();
            }
            else
            {
                KaleidoAssetOrganizerUI.DrawOutputDirectory(this);
                GUILayout.Space(5);
                KaleidoAssetOrganizerUI.DrawSettings(this);
                GUILayout.Space(5);
                KaleidoAssetOrganizerUI.DrawObjectsToOrganize(this);
                GUILayout.Space(5);
                KaleidoAssetOrganizerUI.DrawOrganizeOptions(this);
                GUILayout.Space(5);
                KaleidoAssetOrganizerUI.DrawIgnoreList(this);
                GUILayout.Space(5);
                KaleidoAssetOrganizerUI.DrawOrganizeButton(this);
            }
            KaleidoAssetOrganizerUI.DrawDiscordButton();
            KaleidoAssetOrganizerUI.DrawClearLogCacheButton();
            KaleidoAssetOrganizerUI.DrawFooter();

            // If you change a dropdown toggle or directory text box choice field path, save it immediately
            if (EditorGUI.EndChangeCheck())
            {
                if (folderSettingsForThisOutput && outputBefore != outputDirectory)
                {
                    if (folderLayout == null) folderLayout = KaleidoOrganizerFolderLayout.CreateDefault();
                    folderLayout.Save(outputBefore, true);
                    folderLayout.Load(outputDirectory, true);
                }
                SaveEditorPreferences();
            }

            FitWindowToContent();
        }

        public void ResizeWindow()
        {
            ApplyTabWindowLimits(true);
        }

        float OrganizeDefaultHeight()
        {
            return organizeFitHeight > 320f ? organizeFitHeight : 780f;
        }

        public void ApplyOrganizeDefaultSize()
        {
            ApplyTabWindowLimits(true);
        }

        void ApplyTabWindowLimits(bool snapHeight)
        {
            if (docked)
            {
                Vector2 dockMin = new Vector2(500f, 320f);
                Vector2 dockMax = new Vector2(4000f, 4000f);
                if (minSize != dockMin) minSize = dockMin;
                if (maxSize != dockMax) maxSize = dockMax;
                return;
            }

            float height = OrganizeDefaultHeight();
            Vector2 min = new Vector2(500f, height);
            Vector2 max = uiTab == 0 ? new Vector2(500f, height) : new Vector2(500f, 4000f);
            if (minSize != min) minSize = min;
            if (maxSize != max) maxSize = max;
            if (!snapHeight) return;
            if (uiTab == 0)
            {
                if (Mathf.Abs(position.height - height) > 0.5f)
                    SetWindowHeight(height);
                return;
            }
            if (position.height + 0.5f < height)
                SetWindowHeight(height);
        }

        void SetWindowHeight(float height)
        {
            Rect next = position;
            next.width = 500f;
            next.height = height;
            position = next;
        }

        Rect MakeCenteredRect(float width, float height)
        {
            Rect main = EditorGUIUtility.GetMainWindowPosition();
            return new Rect(
                main.x + Mathf.Round(Mathf.Max(0f, (main.width - width) * 0.5f)),
                main.y + Mathf.Round(Mathf.Max(0f, (main.height - height) * 0.3f)),
                width,
                height);
        }

        public void FitWindowToContent()
        {
            if (Event.current.type != EventType.Repaint) return;

            if (uiTab == 0)
            {
                float measured = Mathf.Ceil(Mathf.Max(320f, GUILayoutUtility.GetLastRect().yMax + 8f));
                if (Mathf.Abs(organizeFitHeight - measured) > 0.5f)
                {
                    organizeFitHeight = measured;
                    EditorPrefs.SetFloat("KVR_OrganizeFitHeight", organizeFitHeight);
                }
                ApplyTabWindowLimits(true);
                return;
            }

            ApplyTabWindowLimits(false);
        }
    }

    public sealed class KaleidoOrganizerFolderLayout
    {
        public const string SlotModels = "models";
        public const string SlotMaterials = "materials";
        public const string SlotTextures = "textures";
        public const string SlotAudio = "audio";
        public const string SlotPrefabs = "prefabs";
        public const string SlotOther = "other";
        public const string SlotAnimations = "animations";
        public const string SlotBlendTrees = "blendTrees";
        public const string SlotMasks = "masks";
        public const string SlotControllers = "controllers";
        public const string SlotMenus = "menus";
        public const string SlotParameters = "parameters";

        public static readonly string[] TypeSlotKeys =
        {
            SlotModels, SlotMaterials, SlotTextures, SlotAudio, SlotPrefabs, SlotOther,
            SlotAnimations, SlotBlendTrees, SlotMasks, SlotControllers, SlotMenus, SlotParameters
        };

        public string models = "FBX";
        public string materials = "Materials";
        public string textures = "Textures";
        public string normals = "Normals";
        public string emissions = "Emissions";
        public string metallic = "Metallic";
        public string roughness = "Roughness";
        public string ao = "AO";
        public string icons = "Icons";
        public string textureMasks = "Masks";
        public string matCaps = "MatCaps";
        public string cubeMaps = "CubeMaps";
        public string audio = "Audio";
        public string prefabs = "Prefabs";
        public string other = "Other";
        public string vrcRoot = "3.0";
        public string animations = "Animations";
        public string blendTrees = "BlendTrees";
        public string avatarMasks = "Avatar Masks";
        public string controllers = "Controllers";
        public string menus = "Menus";
        public string parameters = "VRCExpressionParameters";
        public Dictionary<string, string> typeSlots = new Dictionary<string, string>();

        public static KaleidoOrganizerFolderLayout CreateDefault()
        {
            KaleidoOrganizerFolderLayout layout = new KaleidoOrganizerFolderLayout();
            layout.ResetTypeSlots();
            return layout;
        }

        public void ResetToDefaults()
        {
            models = "FBX";
            materials = "Materials";
            textures = "Textures";
            normals = "Normals";
            emissions = "Emissions";
            metallic = "Metallic";
            roughness = "Roughness";
            ao = "AO";
            icons = "Icons";
            textureMasks = "Masks";
            matCaps = "MatCaps";
            cubeMaps = "CubeMaps";
            audio = "Audio";
            prefabs = "Prefabs";
            other = "Other";
            vrcRoot = "3.0";
            animations = "Animations";
            blendTrees = "BlendTrees";
            avatarMasks = "Avatar Masks";
            controllers = "Controllers";
            menus = "Menus";
            parameters = "VRCExpressionParameters";
            ResetTypeSlots();
        }

        public void ResetTypeSlots()
        {
            typeSlots = new Dictionary<string, string>
            {
                {"GameObject", SlotModels},
                {"Texture2D", SlotTextures},
                {"Cubemap", SlotTextures},
                {"Material", SlotMaterials},
                {"VRCExpressionParameters", SlotParameters},
                {"VRCExpressionsMenu", SlotMenus},
                {"BlendTree", SlotBlendTrees},
                {"AnimationClip", SlotAnimations},
                {"AnimatorOverrideController", SlotControllers},
                {"AnimatorController", SlotControllers},
                {"RuntimeAnimatorController", SlotControllers},
                {"AvatarMask", SlotMasks},
                {"AudioClip", SlotAudio},
                {"Shader", SlotOther},
                {"MonoScript", SlotOther},
                {"DefaultAsset", SlotOther}
            };
        }

        public static string SlotLabel(string slot)
        {
            return slot switch
            {
                SlotModels => "Models",
                SlotMaterials => "Materials",
                SlotTextures => "Textures",
                SlotAudio => "Audio",
                SlotPrefabs => "Prefabs",
                SlotOther => "Other",
                SlotAnimations => "Animations",
                SlotBlendTrees => "Blend Trees",
                SlotMasks => "Avatar Masks",
                SlotControllers => "Controllers",
                SlotMenus => "Menus",
                SlotParameters => "Parameters",
                _ => "Other"
            };
        }

        public string PathForSlot(string slot)
        {
            return slot switch
            {
                SlotModels => Sanitize(models, "FBX"),
                SlotMaterials => Sanitize(materials, "Materials"),
                SlotTextures => Sanitize(textures, "Textures"),
                SlotAudio => Sanitize(audio, "Audio"),
                SlotPrefabs => Sanitize(prefabs, "Prefabs"),
                SlotOther => Sanitize(other, "Other"),
                SlotAnimations => Combine(Sanitize(vrcRoot, "3.0"), Sanitize(animations, "Animations")),
                SlotBlendTrees => Combine(Sanitize(vrcRoot, "3.0"), Sanitize(blendTrees, "BlendTrees")),
                SlotMasks => Combine(Sanitize(vrcRoot, "3.0"), Sanitize(avatarMasks, "Avatar Masks")),
                SlotControllers => Combine(Sanitize(vrcRoot, "3.0"), Sanitize(controllers, "Controllers")),
                SlotMenus => Combine(Sanitize(vrcRoot, "3.0"), Sanitize(menus, "Menus")),
                SlotParameters => Combine(Sanitize(vrcRoot, "3.0"), Sanitize(parameters, "VRCExpressionParameters")),
                _ => Sanitize(other, "Other")
            };
        }

        public string Resolve(string typeName, string assetPath, bool parsePoiyomi)
        {
            if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                return PathForSlot(SlotPrefabs);

            if (!string.IsNullOrEmpty(assetPath))
            {
                string normalizedPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(assetPath);
                if (typeName == "Texture2D"
                    && KaleidoAssetOrganizerHelpers.ActiveMenuIconPaths != null
                    && KaleidoAssetOrganizerHelpers.ActiveMenuIconPaths.Contains(normalizedPath))
                {
                    return Combine(PathForSlot(SlotTextures), Sanitize(icons, "Icons"));
                }
                if ((typeName == "Texture2D" || typeName == "Cubemap")
                    && KaleidoAssetOrganizerHelpers.ActiveMaskTexturePaths != null
                    && KaleidoAssetOrganizerHelpers.ActiveMaskTexturePaths.Contains(normalizedPath))
                {
                    return Combine(PathForSlot(SlotTextures), Sanitize(textureMasks, "Masks"));
                }
                if ((typeName == "Texture2D" || typeName == "Cubemap")
                    && KaleidoAssetOrganizerHelpers.ActiveMatcapTexturePaths != null
                    && KaleidoAssetOrganizerHelpers.ActiveMatcapTexturePaths.Contains(normalizedPath))
                {
                    return Combine(PathForSlot(SlotTextures), Sanitize(matCaps, "MatCaps"));
                }
                if (typeName == "Cubemap" || typeName == "CubemapArray"
                    || KaleidoAssetOrganizerHelpers.IsCubeTexturePath(normalizedPath))
                {
                    return Combine(PathForSlot(SlotTextures), Sanitize(cubeMaps, "CubeMaps"));
                }
                if (typeName == "Texture2D"
                    && (KaleidoAssetOrganizerHelpers.IsNormalTexturePath(normalizedPath)
                        || (KaleidoAssetOrganizerHelpers.ActiveNormalTexturePaths != null
                            && KaleidoAssetOrganizerHelpers.ActiveNormalTexturePaths.Contains(normalizedPath))))
                {
                    return Combine(PathForSlot(SlotTextures), Sanitize(normals, "Normals"));
                }
            }

            if (parsePoiyomi && typeName == "Texture2D" && !string.IsNullOrEmpty(assetPath))
            {
                string lowerName = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
                string texRoot = PathForSlot(SlotTextures);
                if (KaleidoAssetOrganizerHelpers.IsNormalTextureFileName(lowerName))
                    return Combine(texRoot, Sanitize(normals, "Normals"));
                if (lowerName.Contains("emission") || lowerName.Contains("emissive") || lowerName.EndsWith("_e"))
                    return Combine(texRoot, Sanitize(emissions, "Emissions"));
                if (lowerName.Contains("metallic") || lowerName.Contains("metal") || lowerName.EndsWith("_m"))
                    return Combine(texRoot, Sanitize(metallic, "Metallic"));
                if (lowerName.Contains("roughness") || lowerName.Contains("rough") || lowerName.EndsWith("_r"))
                    return Combine(texRoot, Sanitize(roughness, "Roughness"));
                if (KaleidoAssetOrganizerHelpers.IsAoTextureFileName(lowerName))
                    return Combine(texRoot, Sanitize(ao, "AO"));
            }

            string slot = SlotOther;
            if (typeSlots != null && !string.IsNullOrEmpty(typeName) && typeSlots.ContainsKey(typeName))
                slot = typeSlots[typeName];
            return PathForSlot(slot);
        }

        public void Load(string outputDirectory, bool forThisOutput)
        {
            string prefix = PrefPrefix(outputDirectory, forThisOutput);
            models = EditorPrefs.GetString(prefix + "models", "FBX");
            materials = EditorPrefs.GetString(prefix + "materials", "Materials");
            textures = EditorPrefs.GetString(prefix + "textures", "Textures");
            normals = EditorPrefs.GetString(prefix + "normals", "Normals");
            emissions = EditorPrefs.GetString(prefix + "emissions", "Emissions");
            metallic = EditorPrefs.GetString(prefix + "metallic", "Metallic");
            roughness = EditorPrefs.GetString(prefix + "roughness", "Roughness");
            ao = EditorPrefs.GetString(prefix + "ao", "AO");
            icons = EditorPrefs.GetString(prefix + "icons", "Icons");
            textureMasks = EditorPrefs.GetString(prefix + "textureMasks", "Masks");
            matCaps = EditorPrefs.GetString(prefix + "matCaps", "MatCaps");
            cubeMaps = EditorPrefs.GetString(prefix + "cubeMaps", "CubeMaps");
            audio = EditorPrefs.GetString(prefix + "audio", "Audio");
            prefabs = EditorPrefs.GetString(prefix + "prefabs", "Prefabs");
            other = EditorPrefs.GetString(prefix + "other", "Other");
            vrcRoot = EditorPrefs.GetString(prefix + "vrcRoot", "3.0");
            animations = EditorPrefs.GetString(prefix + "animations", "Animations");
            blendTrees = EditorPrefs.GetString(prefix + "blendTrees", "BlendTrees");
            avatarMasks = EditorPrefs.GetString(prefix + "avatarMasks", "Avatar Masks");
            controllers = EditorPrefs.GetString(prefix + "controllers", "Controllers");
            menus = EditorPrefs.GetString(prefix + "menus", "Menus");
            parameters = EditorPrefs.GetString(prefix + "parameters", "VRCExpressionParameters");
            ResetTypeSlots();
            List<string> keys = new List<string>(typeSlots.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                typeSlots[key] = EditorPrefs.GetString(prefix + "slot_" + key, typeSlots[key]);
            }
        }

        public void Save(string outputDirectory, bool forThisOutput)
        {
            string prefix = PrefPrefix(outputDirectory, forThisOutput);
            EditorPrefs.SetString(prefix + "models", models);
            EditorPrefs.SetString(prefix + "materials", materials);
            EditorPrefs.SetString(prefix + "textures", textures);
            EditorPrefs.SetString(prefix + "normals", normals);
            EditorPrefs.SetString(prefix + "emissions", emissions);
            EditorPrefs.SetString(prefix + "metallic", metallic);
            EditorPrefs.SetString(prefix + "roughness", roughness);
            EditorPrefs.SetString(prefix + "ao", ao);
            EditorPrefs.SetString(prefix + "icons", icons);
            EditorPrefs.SetString(prefix + "textureMasks", textureMasks);
            EditorPrefs.SetString(prefix + "matCaps", matCaps);
            EditorPrefs.SetString(prefix + "cubeMaps", cubeMaps);
            EditorPrefs.SetString(prefix + "audio", audio);
            EditorPrefs.SetString(prefix + "prefabs", prefabs);
            EditorPrefs.SetString(prefix + "other", other);
            EditorPrefs.SetString(prefix + "vrcRoot", vrcRoot);
            EditorPrefs.SetString(prefix + "animations", animations);
            EditorPrefs.SetString(prefix + "blendTrees", blendTrees);
            EditorPrefs.SetString(prefix + "avatarMasks", avatarMasks);
            EditorPrefs.SetString(prefix + "controllers", controllers);
            EditorPrefs.SetString(prefix + "menus", menus);
            EditorPrefs.SetString(prefix + "parameters", parameters);
            if (typeSlots == null) return;
            foreach (KeyValuePair<string, string> kvp in typeSlots)
            {
                EditorPrefs.SetString(prefix + "slot_" + kvp.Key, kvp.Value);
            }
        }

        static string PrefPrefix(string outputDirectory, bool forThisOutput)
        {
            if (!forThisOutput) return "KVR_Fold_";
            string path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(outputDirectory);
            int hash = 23;
            for (int i = 0; i < path.Length; i++) hash = hash * 31 + path[i];
            return "KVR_Fold_" + Math.Abs(hash).ToString("X8") + "_";
        }

        static string Sanitize(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            string name = value.Replace("\\", "/").Trim().Trim('/');
            if (string.IsNullOrEmpty(name) || name.Contains("..") || name.IndexOf(':') >= 0) return fallback;
            return name;
        }

        static string Combine(string root, string child)
        {
            if (string.IsNullOrEmpty(root)) return child;
            if (string.IsNullOrEmpty(child)) return root;
            return root + "/" + child;
        }
    }

    public static class KaleidoAssetOrganizerHelpers
    {
        public static void HandleDragAndDrop(Rect dropArea, List<UnityEngine.Object> targetList)
        {
            Event evt = Event.current;
            if ((evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform) && dropArea.Contains(evt.mousePosition))
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (evt.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    foreach (UnityEngine.Object obj in DragAndDrop.objectReferences)
                    {
                        if (obj == null) continue;
                        if (!targetList.Contains(obj))
                        {
                            targetList.Add(obj);
                        }
                    }
                    GUI.changed = true;
                }
                Event.current.Use();
            }
        }

        public static HashSet<string> BuildRecursiveIgnoreMap(List<UnityEngine.Object> rawIgnoreList)
        {
            HashSet<string> subAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<UnityEngine.Object> collectedObjects = new List<UnityEngine.Object>();

            foreach (var root in rawIgnoreList)
            {
                if (root == null) continue;
                // Scene instances are stripped from the organized hierarchy and pruned
                // against remaining renderers. CollectDependencies on those instances
                // would pull the whole avatar prefab and skip too much.
                if ((root is GameObject || root is Component) && !EditorUtility.IsPersistent(root))
                {
                    continue;
                }

                string rootPath = AssetDatabase.GetAssetPath(root);
                if (!string.IsNullOrEmpty(rootPath) && !subAssetPaths.Contains(rootPath))
                {
                    subAssetPaths.Add(rootPath);
                }

                collectedObjects.Add(root);
            }

            if (collectedObjects.Count > 0)
            {
                var deps = EditorUtility.CollectDependencies(collectedObjects.ToArray());
                foreach (var dep in deps)
                {
                    if (dep == null) continue;
                    string depPath = AssetDatabase.GetAssetPath(dep);
                    if (!string.IsNullOrEmpty(depPath) && !subAssetPaths.Contains(depPath)) subAssetPaths.Add(depPath);
                }
            }
            return subAssetPaths;
        }

        public static List<UnityEngine.Object> GetAllObjectsIncludingChildren(List<UnityEngine.Object> roots, List<UnityEngine.Object> ignoreList)
        {
            List<UnityEngine.Object> allObjects = new List<UnityEngine.Object>();
            foreach (var root in roots)
            {
                if (root == null || ignoreList.Contains(root)) continue;
                if (root is GameObject go)
                {
                    allObjects.Add(go);
                    foreach (Transform child in go.transform) CollectChildObjects(child, allObjects, ignoreList);
                }
                else allObjects.Add(root);
            }
            return allObjects;
        }

        private static void CollectChildObjects(Transform parent, List<UnityEngine.Object> list, List<UnityEngine.Object> ignoreList)
        {
            if (parent == null || ignoreList.Contains(parent.gameObject)) return;
            list.Add(parent.gameObject);
            foreach (Transform child in parent) CollectChildObjects(child, list, ignoreList);
        }

        public const string KaleidoEditorFolder = "Assets/KaleidoVR/Editor";
        public const string KaleidoGeneratedFolder = "Assets/KaleidoVR/Generated";
        const string GeneratedPreviewSuffix = " (Optimized Copy)";

        public static bool IsKaleidoReservedPath(string path)
        {
            path = NormalizeAssetPath(path);
            if (string.IsNullOrEmpty(path)) return false;
            return IsSameOrInside(path, KaleidoEditorFolder)
                || IsSameOrInside(path, KaleidoGeneratedFolder);
        }

        public static bool ShouldIgnoreAsset(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;
            if (IsKaleidoReservedPath(path)) return true;
            string lower = path.ToLowerInvariant();
            return lower.EndsWith(".cs") || lower.EndsWith(".dll") || lower.EndsWith(".asmdef") || lower.EndsWith(".pdb")
                   || lower.EndsWith(".meta") || lower.StartsWith("packages/")
                   || lower == "assets/editor" || lower.StartsWith("assets/editor/")
                   || lower.StartsWith("library/") || lower.StartsWith("resources/unity_builtin_extra")
                   || lower.Contains("unity default resources") || lower.Contains("unity_builtin_extra");
        }

        public static bool IsGeneratedPreviewObject(UnityEngine.Object obj)
        {
            if (obj == null) return false;
            GameObject go = obj as GameObject;
            if (go == null && obj is Component component) go = component.gameObject;
            if (go != null && go.name.IndexOf(GeneratedPreviewSuffix, StringComparison.Ordinal) >= 0)
                return true;

            string path = AssetDatabase.GetAssetPath(obj);
            if (IsKaleidoReservedPath(path)) return true;
            if (go == null) return false;

            string ownPath = AssetDatabase.GetAssetPath(go);
            if (IsKaleidoReservedPath(ownPath)) return true;
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            return IsKaleidoReservedPath(prefabPath);
        }

        public static bool SelectionIncludesGeneratedPreview(List<UnityEngine.Object> selected)
        {
            if (selected == null) return false;
            for (int i = 0; i < selected.Count; i++)
            {
                if (IsGeneratedPreviewObject(selected[i])) return true;
            }
            return false;
        }

        public static string NormalizeAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            return path.Replace("\\", "/").Trim().TrimEnd('/');
        }

        public static bool IsCubeTexturePath(string path)
        {
            path = NormalizeAssetPath(path);
            if (string.IsNullOrEmpty(path)) return false;
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            return importer != null && importer.textureShape == TextureImporterShape.TextureCube;
        }

        public static bool IsNormalTexturePath(string path)
        {
            path = NormalizeAssetPath(path);
            if (string.IsNullOrEmpty(path)) return false;
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            return importer != null && importer.textureType == TextureImporterType.NormalMap;
        }

        public static bool IsNormalTextureFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            if (fileName.IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (fileName.EndsWith("_n", StringComparison.OrdinalIgnoreCase)) return true;
            return TextureFileNameHasToken(fileName, "nrm", "nrml", "norm", "nml", "bump", "nor");
        }

        public static bool IsAoTextureFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            if (fileName.IndexOf("occlusion", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return TextureFileNameHasToken(fileName, "ao", "occ");
        }

        public static bool TextureFileNameHasToken(string fileName, params string[] tokens)
        {
            if (string.IsNullOrEmpty(fileName) || tokens == null || tokens.Length == 0) return false;
            string[] parts = fileName.ToLowerInvariant().Split(new[] { '_', '-', '.', ' ', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                for (int t = 0; t < tokens.Length; t++)
                {
                    string token = tokens[t];
                    if (string.IsNullOrEmpty(token)) continue;
                    if (part == token) return true;
                    if (token == "ao" && part.StartsWith("ao", StringComparison.Ordinal) && AoTokenHasOnlyDigitsAfter(part))
                        return true;
                }
            }
            return false;
        }

        static bool AoTokenHasOnlyDigitsAfter(string part)
        {
            if (part.Length <= 2) return part == "ao";
            for (int i = 2; i < part.Length; i++)
            {
                if (part[i] < '0' || part[i] > '9') return false;
            }
            return true;
        }

        public static bool IsInsideAssets(string path)
        {
            path = NormalizeAssetPath(path);
            return path.Equals("Assets", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSameOrInside(string path, string folder)
        {
            path = NormalizeAssetPath(path);
            folder = NormalizeAssetPath(folder);
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(folder)) return false;
            return path.Equals(folder, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryNormalizeOutputDirectory(string raw, out string output, out string error)
        {
            output = NormalizeAssetPath(raw);
            error = null;
            if (string.IsNullOrEmpty(output) || !IsInsideAssets(output))
            {
                error = "Output folder must be inside this project's Assets folder.";
                return false;
            }
            if (output.Equals("Assets", StringComparison.OrdinalIgnoreCase))
            {
                error = "Pick a folder under Assets, not the Assets root. Organizing into Assets would scatter FBX, Materials, and 3.0 folders across the project.";
                return false;
            }
            if (output.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
            {
                error = "Output folder cannot be inside Packages.";
                return false;
            }
            if (IsKaleidoReservedPath(output))
            {
                error = "Output folder cannot be inside Assets/KaleidoVR/Editor or Assets/KaleidoVR/Generated.";
                return false;
            }
            return true;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }
            return name.Trim();
        }

        public static string ResolveExportTypeName(string path, UnityEngine.Object mainAsset, UnityEngine.Object fallback)
        {
            if (!string.IsNullOrEmpty(path))
            {
                if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".blend", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    return "GameObject";
                }
                if (path.EndsWith(".controller", StringComparison.OrdinalIgnoreCase)) return "AnimatorController";
                if (path.EndsWith(".overrideController", StringComparison.OrdinalIgnoreCase)) return "AnimatorOverrideController";
                if (path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase)) return "AnimationClip";
                if (path.EndsWith(".mask", StringComparison.OrdinalIgnoreCase)) return "AvatarMask";
                if (path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) return "Material";
            }

            string typeName = mainAsset != null ? mainAsset.GetType().Name : (fallback != null ? fallback.GetType().Name : string.Empty);
            if ((typeName == "MonoBehaviour" || typeName == "DefaultAsset") && !string.IsNullOrEmpty(path))
            {
                string lowerName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (lowerName.Contains("expression") && (lowerName.Contains("param") || lowerName.Contains("parameter")))
                {
                    return "VRCExpressionParameters";
                }
                if (lowerName.Contains("menu"))
                {
                    return "VRCExpressionsMenu";
                }
            }
            return typeName;
        }

        public static string AliasOrganizeType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return typeName;
            return typeName switch
            {
                "Sprite" => "Texture2D",
                "Texture2DArray" => "Texture2D",
                "Texture3D" => "Texture2D",
                "RenderTexture" => "Texture2D",
                "MovieTexture" => "Texture2D",
                "CubemapArray" => "Cubemap",
                "RuntimeAnimatorController" => "AnimatorController",
                _ => typeName
            };
        }

        public static string InferTransferAction(Dictionary<string, string> options)
        {
            if (options == null) return "Ignore";
            int copy = 0, move = 0;
            foreach (KeyValuePair<string, string> kvp in options)
            {
                if (kvp.Key == "Shader" || kvp.Key == "MonoScript" || kvp.Key == "DefaultAsset") continue;
                if (kvp.Value == "Move") move++;
                else if (kvp.Value == "Copy") copy++;
            }
            if (move > 0 && copy == 0) return "Move";
            if (copy > 0 && move == 0) return "Copy";
            return "Ignore";
        }

        public static string ResolveOrganizeAction(Dictionary<string, string> options, string typeName)
        {
            if (options == null) return "Ignore";
            string key = AliasOrganizeType(typeName);
            if (!string.IsNullOrEmpty(key) && options.ContainsKey(key)) return options[key];
            if (!string.IsNullOrEmpty(typeName) && options.ContainsKey(typeName)) return options[typeName];
            return InferTransferAction(options);
        }

        public static KaleidoOrganizerFolderLayout ActiveFolderLayout;
        public static HashSet<string> ActiveMenuIconPaths;
        public static HashSet<string> ActiveMaskTexturePaths;
        public static HashSet<string> ActiveMatcapTexturePaths;
        public static HashSet<string> ActiveNormalTexturePaths;

        public static string GetTargetFolder(string typeName, string assetPath = "", bool parsePoiyomi = false)
        {
            KaleidoOrganizerFolderLayout layout = ActiveFolderLayout ?? KaleidoOrganizerFolderLayout.CreateDefault();
            return layout.Resolve(typeName, assetPath, parsePoiyomi);
        }
    }

    public static class KaleidoAssetOrganizerLogic
    {
        public static void OrganizeAssets(KaleidoAssetOrganizer window)
        {
            string logDir = GetOrganizerLogDirectory();
            Directory.CreateDirectory(logDir);
            string logFile = Path.Combine(logDir, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + "_organizer_log.txt");

            List<string> logEntries = new List<string>() { "KaleidoVR Asset Organization Pipeline Began at " + DateTime.Now };
            Dictionary<string, string> movedAssetsMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> copiedAssetsMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> copiedDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> originalsToDeleteAfterMove = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<int> protectedInstanceIds = BuildProtectedInstanceIds(window.objectsToOrganize);
            HashSet<string> protectedAssetPaths = BuildProtectedAssetPaths(window.objectsToOrganize);
            HashSet<string> poiyomiUnlockedToRelock = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string savedPrefabPath = null;
            string savedScenePath = null;
            s_thryOptimizerLogged = false;

            try
            {
                KaleidoAssetOrganizerHelpers.ActiveFolderLayout = window != null && window.folderLayout != null
                    ? window.folderLayout
                    : KaleidoOrganizerFolderLayout.CreateDefault();

                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorUtility.DisplayDialog("KaleidoVR Asset Organizer", "Exit Play Mode before organizing assets.", "OK");
                    return;
                }

                if (KaleidoAssetOrganizerHelpers.SelectionIncludesGeneratedPreview(window.objectsToOrganize))
                {
                    EditorUtility.DisplayDialog(
                        "KaleidoVR Asset Organizer",
                        "The selected object is a generated preview copy, or it lives under Assets/KaleidoVR/Editor or Assets/KaleidoVR/Generated.\n\nDrop the original avatar FBX or prefab instead. Those Kaleido folders stay in place.",
                        "OK");
                    return;
                }

                if (!KaleidoAssetOrganizerHelpers.TryNormalizeOutputDirectory(window.outputDirectory, out string outputDirectory, out string outputError))
                {
                    EditorUtility.DisplayDialog("KaleidoVR Asset Organizer", outputError, "OK");
                    return;
                }
                window.outputDirectory = outputDirectory;
                window.SaveEditorPreferences();

                if (IsSelectionAlreadyInOutput(window.objectsToOrganize, outputDirectory))
                {
                    EditorUtility.DisplayDialog(
                        "KaleidoVR Asset Organizer",
                        "The selected object already lives in the output folder.\n\nDrop the original avatar FBX or prefab from its source folder (for example MisterPink/Velle), pick a new empty output folder, and Organize again.\n\nOrganizing the result back into itself will not move leftover files out of the original pack.",
                        "OK");
                    return;
                }

                Debug.Log("[KaleidoVR] Running integrated avatar asset organization tool...");
                window.autoParsePoiyomi = true;
                window.autoSetupVRCDescriptor = true;

                EditorUtility.DisplayProgressBar("KaleidoVR Asset Organizer", "Preparing output folders...", 0.02f);

                HashSet<string> fullyIgnoredAssetPaths = KaleidoAssetOrganizerHelpers.BuildRecursiveIgnoreMap(window.ignoreList);
                HashSet<GameObject> ignoredHierarchy = BuildIgnoredGameObjectSet(window.ignoreList, window.objectsToOrganize);

                if (!PrepareOutputFolders(outputDirectory, logEntries))
                {
                    EditorUtility.DisplayDialog("KaleidoVR Asset Organizer", "Could not create the output folder inside Assets. Check the Console and pick another folder.", "OK");
                    return;
                }

                int copied = 0, moved = 0, ignored = 0;
                HashSet<string> projectAssetPaths = CollectProjectAssetPaths(window.objectsToOrganize, window.ignoreList, ignoredHierarchy, logEntries);
                KaleidoAssetOrganizerHelpers.ActiveMenuIconPaths = CollectMenuIconPaths(projectAssetPaths);
                if (KaleidoAssetOrganizerHelpers.ActiveMenuIconPaths.Count > 0)
                {
                    logEntries.Add("VRChat menu icons: " + KaleidoAssetOrganizerHelpers.ActiveMenuIconPaths.Count);
                }
                KaleidoAssetOrganizerHelpers.ActiveMaskTexturePaths = CollectMaskTexturePaths(projectAssetPaths);
                if (KaleidoAssetOrganizerHelpers.ActiveMaskTexturePaths.Count > 0)
                {
                    logEntries.Add("LilToon / Poiyomi mask textures: " + KaleidoAssetOrganizerHelpers.ActiveMaskTexturePaths.Count);
                }
                KaleidoAssetOrganizerHelpers.ActiveMatcapTexturePaths = CollectMatcapTexturePaths(projectAssetPaths);
                if (KaleidoAssetOrganizerHelpers.ActiveMatcapTexturePaths.Count > 0)
                {
                    logEntries.Add("LilToon / Poiyomi matcap textures: " + KaleidoAssetOrganizerHelpers.ActiveMatcapTexturePaths.Count);
                }
                KaleidoAssetOrganizerHelpers.ActiveNormalTexturePaths = CollectNormalTexturePaths(projectAssetPaths);
                if (KaleidoAssetOrganizerHelpers.ActiveNormalTexturePaths.Count > 0)
                {
                    logEntries.Add("LilToon / Poiyomi normal textures: " + KaleidoAssetOrganizerHelpers.ActiveNormalTexturePaths.Count);
                }

                if (projectAssetPaths.Count == 0)
                {
                    logEntries.Add("No project assets were found on the selected objects.");
                    EditorUtility.DisplayDialog(
                        "KaleidoVR Asset Organizer",
                        "The selected Hierarchy object did not resolve to any project assets.\n\nDrop the avatar's FBX or prefab from the Project window, or a scene instance that still has a prefab/model source.",
                        "OK");
                    return;
                }

                List<string> dependencies = new List<string>(projectAssetPaths);
                dependencies.Sort(CompareTransferOrder);
                HashSet<string> selectedRootPrefabPaths = CollectSelectedPrefabAssetPaths(window.objectsToOrganize);
                HashSet<string> directReferencedPaths = CollectDirectReferencedPaths(window.objectsToOrganize);
                Dictionary<string, string> outputFileNames;
                Dictionary<string, string> canonicalCopySources = BuildCanonicalCopySources(dependencies, window, fullyIgnoredAssetPaths, directReferencedPaths, out outputFileNames);

                int totalAssets = Mathf.Max(1, dependencies.Count);
                int currentAssetIndex = 0;
                HashSet<string> processedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                // CopyAsset/MoveAsset run with a live Asset Database so folder creation and
                // unique-path checks work the same on 2022.3.22f1 and Unity 6.
                // (AssetDatabase.AssetEditingScope is 2023.1+ only — do not use it here.)

                foreach (string path in dependencies)
                {
                    currentAssetIndex++;
                    if (string.IsNullOrEmpty(path)) continue;

                    float progressPercentage = (float)currentAssetIndex / totalAssets;
                    EditorUtility.DisplayProgressBar(
                        "KaleidoVR Asset Organizer",
                        $"Batch Transferring Assets Safely ({currentAssetIndex}/{totalAssets}): {Path.GetFileName(path)}",
                        progressPercentage
                    );

                    if (processedPaths.Contains(path)) continue;
                    processedPaths.Add(path);

                    if (canonicalCopySources.TryGetValue(path, out string canonicalSource)
                        && !string.IsNullOrEmpty(canonicalSource)
                        && !canonicalSource.Equals(path, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!processedPaths.Contains(canonicalSource))
                        {
                            processedPaths.Add(canonicalSource);
                            outputFileNames.TryGetValue(canonicalSource, out string canonicalOutputName);
                            CopyOneOrganizedAsset(canonicalSource, canonicalOutputName, window, fullyIgnoredAssetPaths, selectedRootPrefabPaths, copiedAssetsMap, copiedDestinations, movedAssetsMap, originalsToDeleteAfterMove, processedPaths, logEntries, ref copied, ref moved, ref ignored);
                        }

                        string normalizedAlias = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);
                        string normalizedCanonical = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(canonicalSource);
                        if (copiedAssetsMap.TryGetValue(normalizedCanonical, out string sharedDest))
                        {
                            copiedAssetsMap[normalizedAlias] = sharedDest;
                            movedAssetsMap[normalizedAlias] = sharedDest;
                            logEntries.Add("Same file as " + canonicalSource + ": " + path + " -> " + sharedDest);
                            continue;
                        }
                    }

                    if (AssetDatabase.IsValidFolder(path)) continue;

                    if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path) || fullyIgnoredAssetPaths.Contains(path))
                    {
                        ignored++;
                        logEntries.Add("Ignored: " + path);
                        continue;
                    }

                    UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(path);
                    string typeName = KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, mainAsset, mainAsset);

                    string action = KaleidoAssetOrganizerHelpers.ResolveOrganizeAction(window.organizeOptions, typeName);
                    if (action == "Ignore")
                    {
                        ignored++;
                        logEntries.Add("Export Ignore: " + path);
                        continue;
                    }

                    // A dependency already in this output folder is a previous sort.
                    // Copy it to a unique path and never delete it, so this run stays isolated.
                    if (KaleidoAssetOrganizerHelpers.IsSameOrInside(path, window.outputDirectory))
                    {
                        outputFileNames.TryGetValue(path, out string isolatedOutputName);
                        if (!TryCopyOrganizedAsset(path, window.outputDirectory, typeName, window.autoParsePoiyomi, copiedAssetsMap, copiedDestinations, movedAssetsMap, processedPaths, logEntries, "Isolated copy from existing organized file", isolatedOutputName))
                        {
                            movedAssetsMap[path] = path;
                            logEntries.Add("Already in output: " + path);
                        }
                        else
                        {
                            copied++;
                        }
                        continue;
                    }

                    if (action == "Copy" || action == "Move")
                    {
                        if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        {
                            if (action == "Move" && selectedRootPrefabPaths.Contains(path))
                                originalsToDeleteAfterMove.Add(path);
                            logEntries.Add("Skipped prefab copy; the organized prefab is packed from the Hierarchy: " + path);
                            continue;
                        }

                        // Both modes copy so the output always has new GUIDs. Move deletes
                        // the source files later, after remaining references are retargeted.
                        outputFileNames.TryGetValue(path, out string copyOutputName);
                        if (!TryCopyOrganizedAsset(path, window.outputDirectory, typeName, window.autoParsePoiyomi, copiedAssetsMap, copiedDestinations, movedAssetsMap, processedPaths, logEntries, action == "Move" ? "Moved" : "Copied", copyOutputName))
                        {
                            Debug.LogWarning("[KaleidoVR] " + action + " failed for " + path);
                            continue;
                        }

                        if (action == "Move")
                        {
                            moved++;
                            originalsToDeleteAfterMove.Add(path);
                        }
                        else
                        {
                            copied++;
                        }
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                // Unlock copied Poiyomi materials before remapping so texture slots can
                // follow the new files. Lock every new Poiyomi material after organize.
                UnlockPoiyomiMaterialsAtPaths(copiedAssetsMap.Values, poiyomiUnlockedToRelock, logEntries);

                // Copy and Move both land as new-GUID files. Remap those copies onto each other
                // before the originals are deleted.
                RemapCopiedAssetReferences(copiedAssetsMap, protectedAssetPaths);
                RemapCopiedMaterialTextures(copiedAssetsMap, logEntries);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                string safePrefabName = KaleidoAssetOrganizerHelpers.SanitizeFileName(window.prefabName);
                if (string.IsNullOrEmpty(safePrefabName)) safePrefabName = KaleidoAssetOrganizer.SAMPLE_PREFAB_NAME;
                string transferActionName = moved > 0 ? "Move" : (copied > 0 ? "Copy" : "Ignore");
                string organizedObjectName = safePrefabName;
                string prefabFileName = safePrefabName;
                GameObject finalTargetRoot = null;
                List<GameObject> instantiatedInstances = new List<GameObject>();

                try
                {
                    List<GameObject> activeTargetGameObjects = new List<GameObject>();
                    foreach (var obj in window.objectsToOrganize)
                    {
                        if (obj is GameObject go) activeTargetGameObjects.Add(go);
                    }

                    if (activeTargetGameObjects.Count == 1)
                    {
                        finalTargetRoot = InstantiateForPrefab(activeTargetGameObjects[0], protectedInstanceIds);
                        if (finalTargetRoot != null)
                        {
                            finalTargetRoot.name = organizedObjectName;
                            instantiatedInstances.Add(finalTargetRoot);
                        }
                    }
                    else if (activeTargetGameObjects.Count > 1)
                    {
                        finalTargetRoot = new GameObject(organizedObjectName);
                        foreach (var go in activeTargetGameObjects)
                        {
                            GameObject instance = InstantiateForPrefab(go, protectedInstanceIds);
                            if (instance != null)
                            {
                                instance.transform.SetParent(finalTargetRoot.transform);
                                instantiatedInstances.Add(instance);
                            }
                        }
                    }

                    if (finalTargetRoot != null && !IsProtectedObject(finalTargetRoot, protectedInstanceIds))
                    {
                        UnpackAllPrefabInstances(finalTargetRoot, protectedInstanceIds);

                        StripIgnoredObjectsFromOrganizedHierarchy(
                            instantiatedInstances,
                            activeTargetGameObjects,
                            window.ignoreList,
                            protectedInstanceIds,
                            logEntries);

                        int hierarchyMaterials;
                        RemapOrganizedObject(finalTargetRoot, copiedAssetsMap, protectedInstanceIds, out hierarchyMaterials);
                        if (hierarchyMaterials > 0)
                        {
                            logEntries.Add("Retargeted hierarchy materials: " + hierarchyMaterials);
                        }

                        if (window.autoSetupVRCDescriptor && activeTargetGameObjects.Count <= 1)
                        {
                            ApplyVRCDescriptorSetup(finalTargetRoot, activeTargetGameObjects[0], copiedAssetsMap);
                        }

                        string prefabFolderName = KaleidoAssetOrganizerHelpers.GetTargetFolder("PrefabRoot", ".prefab", false);
                        string prefabFolder = $"{window.outputDirectory}/{prefabFolderName}".Replace("\\", "/");
                        string prefabPath = $"{prefabFolder}/{prefabFileName}.prefab";
                        if (!EnsureSingleAssetDirectory(prefabFolder))
                        {
                            logEntries.Add("Prefab folder create failed: " + prefabFolder);
                        }
                        else
                        {
                            if (protectedAssetPaths.Contains(prefabPath) || AssetDatabase.LoadMainAssetAtPath(prefabPath) != null)
                            {
                                prefabPath = AssetDatabase.GenerateUniqueAssetPath(prefabPath);
                            }
                            AssetDatabase.SaveAssets();
                            PrefabUtility.SaveAsPrefabAsset(finalTargetRoot, prefabPath);
                            savedPrefabPath = prefabPath;
                            logEntries.Add("Prefab saved: " + prefabPath);
                        }

                        bool consumedWorkingRoot;
                        savedScenePath = SaveOrganizedScene(window, finalTargetRoot, savedPrefabPath, organizedObjectName, copiedAssetsMap, logEntries, out consumedWorkingRoot);
                        if (consumedWorkingRoot) finalTargetRoot = null;

                        Debug.Log($"[KaleidoVR] Pipeline operations finalized. Backup file records mapped independently.");
                    }
                }
                finally
                {
                    if (finalTargetRoot != null)
                    {
                        UnityEngine.Object.DestroyImmediate(finalTargetRoot);
                    }
                }
                Debug.Log($"[KaleidoVR] Pipeline Complete. Copied={copied}, Moved={moved}, Ignored={ignored}");
                logEntries.Add($"Pipeline Complete. Copied={copied}, Moved={moved}, Ignored={ignored}");
                // Copy never writes outside this run's new files. Move retargets every
                // remaining project/scene reference (including earlier organize folders)
                // so those copies follow the new files before the sources are deleted.
                List<LeftoverOriginalPrefab> leftoverOriginalPrefabs = new List<LeftoverOriginalPrefab>();
                if (originalsToDeleteAfterMove.Count > 0)
                {
                    Dictionary<string, string> movedOnlyMap = BuildMovedOnlyMap(copiedAssetsMap, originalsToDeleteAfterMove);
                    HashSet<string> selectedMovedPrefabPaths = CollectSelectedMovedPrefabPaths(window.objectsToOrganize, originalsToDeleteAfterMove);
                    RetargetProjectReferencesToMovedAssets(window.objectsToOrganize, copiedAssetsMap, movedOnlyMap, originalsToDeleteAfterMove, protectedAssetPaths, poiyomiUnlockedToRelock, logEntries);
                    RetargetLoadedScenesToMovedAssets(movedOnlyMap, protectedInstanceIds, selectedMovedPrefabPaths, logEntries);
                    RetargetOriginalsToNewAssets(window.objectsToOrganize, movedOnlyMap, originalsToDeleteAfterMove, selectedMovedPrefabPaths, leftoverOriginalPrefabs, logEntries);
                }
                if (window.renameOldAndNewObjects)
                {
                    RenameOriginalObjectsForTransfer(window.objectsToOrganize, originalsToDeleteAfterMove, transferActionName, logEntries);
                }
                OrderSelectedScenesCameraLightAboveAvatars(window.objectsToOrganize);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                KeepMovedSourcesIfStillReferenced(originalsToDeleteAfterMove, copiedDestinations, logEntries);
                DeleteMovedSourceAssets(originalsToDeleteAfterMove, window.outputDirectory, logEntries);
                SaveLeftoverOriginalPrefabs(leftoverOriginalPrefabs, window.outputDirectory, logEntries);
                RemoveEmptyOutputFolders(window.outputDirectory, logEntries);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                RevealOutputDirectory(window.outputDirectory);

                if (copied == 0 && moved == 0)
                {
                    EditorUtility.DisplayDialog(
                        "KaleidoVR Asset Organizer",
                        "No assets were copied or moved.\n\nCheck that the selected object references Project assets (FBX, prefab, materials) and that the output folder is not the same folder those assets already live in.",
                        "OK");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[KaleidoVR] Critical error during organization: " + ex);
                logEntries.Add("Critical error: " + ex);
            }
            finally
            {
                KaleidoAssetOrganizerHelpers.ActiveFolderLayout = null;
                KaleidoAssetOrganizerHelpers.ActiveMenuIconPaths = null;
                KaleidoAssetOrganizerHelpers.ActiveMaskTexturePaths = null;
                KaleidoAssetOrganizerHelpers.ActiveMatcapTexturePaths = null;
                KaleidoAssetOrganizerHelpers.ActiveNormalTexturePaths = null;
                LockCopiedPoiyomiMaterials(copiedDestinations, logEntries);
                if (poiyomiUnlockedToRelock.Count > 0)
                {
                    RelockPoiyomiMaterials(poiyomiUnlockedToRelock, logEntries);
                    poiyomiUnlockedToRelock.Clear();
                }
                if (copiedAssetsMap.Count > 0)
                {
                    RemapCopiedMaterialTextures(copiedAssetsMap, logEntries);
                    AssetDatabase.SaveAssets();
                }
                if (copiedAssetsMap.Count > 0
                    && (!string.IsNullOrEmpty(savedPrefabPath) || !string.IsNullOrEmpty(savedScenePath)))
                {
                    RetargetOrganizedOutputMaterials(savedPrefabPath, savedScenePath, copiedAssetsMap, logEntries);
                }
                EditorUtility.ClearProgressBar();
                try
                {
                    File.WriteAllLines(logFile, logEntries.ToArray());
                }
                catch (Exception logEx)
                {
                    Debug.LogWarning("[KaleidoVR] Could not write organizer log: " + logEx.Message);
                }
            }
        }

        private static bool TryCopyOrganizedAsset(
            string path,
            string outputDirectory,
            string typeName,
            bool parsePoiyomi,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<string> copiedDestinations,
            Dictionary<string, string> movedAssetsMap,
            HashSet<string> processedPaths,
            List<string> logEntries,
            string logPrefix,
            string outputFileName)
        {
            string normalizedSource = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);
            string targetFolder = KaleidoAssetOrganizerHelpers.GetTargetFolder(
                KaleidoAssetOrganizerHelpers.AliasOrganizeType(typeName), path, parsePoiyomi);
            string localAssetFolder = $"{outputDirectory}/{targetFolder}".Replace("\\", "/");
            if (!EnsureSingleAssetDirectory(localAssetFolder))
            {
                if (logEntries != null) logEntries.Add("Folder create failed: " + localAssetFolder);
                Debug.LogWarning("[KaleidoVR] Could not create output folder: " + localAssetFolder);
                return false;
            }

            string copiedFileName = string.IsNullOrEmpty(outputFileName) ? Path.GetFileName(path) : outputFileName;
            string targetPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(
                $"{outputDirectory}/{targetFolder}/{copiedFileName}");
            if (path.Equals(targetPath, StringComparison.OrdinalIgnoreCase)
                || copiedDestinations.Contains(targetPath)
                || AssetDatabase.LoadMainAssetAtPath(targetPath) != null)
            {
                targetPath = AssetDatabase.GenerateUniqueAssetPath(targetPath);
            }

            if (string.IsNullOrEmpty(targetPath) || !AssetDatabase.CopyAsset(path, targetPath))
            {
                if (logEntries != null) logEntries.Add(logPrefix + " failed: " + path);
                return false;
            }

            string normalizedTarget = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(targetPath);
            copiedAssetsMap[normalizedSource] = normalizedTarget;
            copiedDestinations.Add(normalizedTarget);
            movedAssetsMap[normalizedSource] = normalizedTarget;
            processedPaths.Add(normalizedTarget);
            if (IsModelFile(normalizedTarget)) RemapModelImporterMaterials(normalizedTarget, logEntries);
            if (logEntries != null) logEntries.Add(logPrefix + ": " + path + " -> " + normalizedTarget);
            return true;
        }

        private static void CopyOneOrganizedAsset(
            string path,
            string outputFileName,
            KaleidoAssetOrganizer window,
            HashSet<string> fullyIgnoredAssetPaths,
            HashSet<string> selectedRootPrefabPaths,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<string> copiedDestinations,
            Dictionary<string, string> movedAssetsMap,
            HashSet<string> originalsToDeleteAfterMove,
            HashSet<string> processedPaths,
            List<string> logEntries,
            ref int copied,
            ref int moved,
            ref int ignored)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path) || (fullyIgnoredAssetPaths != null && fullyIgnoredAssetPaths.Contains(path)))
            {
                ignored++;
                if (logEntries != null) logEntries.Add("Ignored: " + path);
                return;
            }

            UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(path);
            string typeName = KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, mainAsset, mainAsset);
            string action = KaleidoAssetOrganizerHelpers.ResolveOrganizeAction(window.organizeOptions, typeName);
            if (action == "Ignore")
            {
                ignored++;
                if (logEntries != null) logEntries.Add("Export Ignore: " + path);
                return;
            }

            if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                if (action == "Move" && selectedRootPrefabPaths != null && selectedRootPrefabPaths.Contains(path))
                    originalsToDeleteAfterMove.Add(path);
                if (logEntries != null) logEntries.Add("Skipped prefab copy; the organized prefab is packed from the Hierarchy: " + path);
                return;
            }

            string logPrefix = action == "Move" ? "Moved" : "Copied";
            if (KaleidoAssetOrganizerHelpers.IsSameOrInside(path, window.outputDirectory))
                logPrefix = "Isolated copy from existing organized file";

            if (!TryCopyOrganizedAsset(path, window.outputDirectory, typeName, window.autoParsePoiyomi, copiedAssetsMap, copiedDestinations, movedAssetsMap, processedPaths, logEntries, logPrefix, outputFileName))
            {
                Debug.LogWarning("[KaleidoVR] " + action + " failed for " + path);
                return;
            }

            if (logPrefix == "Isolated copy from existing organized file" || action != "Move")
            {
                copied++;
                return;
            }

            moved++;
            originalsToDeleteAfterMove.Add(path);
        }

        private static readonly System.Text.RegularExpressions.Regex GuidReferencePattern =
            new System.Text.RegularExpressions.Regex("guid: ([0-9a-fA-F]{32})");

        private static Dictionary<string, string> BuildCanonicalCopySources(
            List<string> dependencies,
            KaleidoAssetOrganizer window,
            HashSet<string> fullyIgnoredAssetPaths,
            HashSet<string> directReferencedPaths,
            out Dictionary<string, string> outputFileNames)
        {
            Dictionary<string, string> canonical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            outputFileNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (dependencies == null || window == null) return canonical;

            string root = GetProjectRootPath();
            Dictionary<string, string> folderByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, HashSet<string>> namesByFolder = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            List<string> candidates = new List<string>();
            foreach (string path in dependencies)
            {
                if (!IsMergeCandidate(path, window, fullyIgnoredAssetPaths)) continue;
                string folder = TargetFolderForPath(path, window);
                folderByPath[path] = folder;
                candidates.Add(path);
                if (!namesByFolder.TryGetValue(folder, out HashSet<string> names))
                {
                    names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    namesByFolder[folder] = names;
                }
                names.Add(Path.GetFileName(path));
            }

            List<string> groupKeys = new List<string>();
            Dictionary<string, List<string>> groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in candidates)
            {
                string folder = folderByPath[path];
                string desired = DesiredCopyName(path, namesByFolder[folder], root);
                string key = folder + "/" + desired;
                if (!groups.TryGetValue(key, out List<string> group))
                {
                    group = new List<string>();
                    groups[key] = group;
                    groupKeys.Add(key);
                }
                group.Add(path);
            }

            Dictionary<string, string> guidToPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in candidates)
            {
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (!string.IsNullOrEmpty(guid)) guidToPath[guid] = path;
            }

            Dictionary<string, string> tokenCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> laterFolders = new List<string>();
            List<string> laterDesired = new List<string>();
            List<List<string>> laterMembers = new List<List<string>>();

            foreach (string key in groupKeys)
            {
                int slash = key.LastIndexOf('/');
                string folder = key.Substring(0, slash);
                string desired = key.Substring(slash + 1);
                string folderFull = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(window.outputDirectory + "/" + folder);

                List<List<string>> sameContent = SplitByContent(groups[key], guidToPath, tokenCache, root);
                int primary = ChoosePrimaryGroup(sameContent, desired, directReferencedPaths);
                string primaryName = ReserveCopyName(folderFull, desired, desired, reserved, root);
                AssignCopyGroup(sameContent[primary], primaryName, directReferencedPaths, canonical, outputFileNames);

                for (int i = 0; i < sameContent.Count; i++)
                {
                    if (i == primary) continue;
                    laterFolders.Add(folderFull);
                    laterDesired.Add(desired);
                    laterMembers.Add(sameContent[i]);
                }
            }

            for (int i = 0; i < laterMembers.Count; i++)
            {
                string source = ChooseCopyRepresentative(laterMembers[i], null, directReferencedPaths);
                string name = ReserveCopyName(laterFolders[i], Path.GetFileName(source), laterDesired[i], reserved, root);
                AssignCopyGroup(laterMembers[i], name, directReferencedPaths, canonical, outputFileNames);
            }

            return canonical;
        }

        private static bool IsMergeCandidate(string path, KaleidoAssetOrganizer window, HashSet<string> fullyIgnoredAssetPaths)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return false;
            if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) return false;
            if (fullyIgnoredAssetPaths != null && fullyIgnoredAssetPaths.Contains(path)) return false;
            if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) return false;
            UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(path);
            string typeName = KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, mainAsset, mainAsset);
            string action = KaleidoAssetOrganizerHelpers.ResolveOrganizeAction(window.organizeOptions, typeName);
            if (action == "Ignore") return false;
            if (KaleidoAssetOrganizerHelpers.IsSameOrInside(path, window.outputDirectory)) return true;
            return action == "Copy";
        }

        private static string TargetFolderForPath(string path, KaleidoAssetOrganizer window)
        {
            UnityEngine.Object mainAsset = AssetDatabase.LoadMainAssetAtPath(path);
            string typeName = KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, mainAsset, mainAsset);
            return KaleidoAssetOrganizerHelpers.GetTargetFolder(
                KaleidoAssetOrganizerHelpers.AliasOrganizeType(typeName), path, window.autoParsePoiyomi);
        }

        // " 1" through " 99" is what Unity adds when the name was already taken in that folder.
        private static string DesiredCopyName(string path, HashSet<string> namesInTargetFolder, string root)
        {
            string fileName = Path.GetFileName(path);
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);
            int space = stem.LastIndexOf(' ');
            if (space <= 0 || space >= stem.Length - 1) return fileName;
            string tail = stem.Substring(space + 1);
            if (tail.Length > 2 || tail[0] < '1' || tail[0] > '9') return fileName;
            for (int i = 1; i < tail.Length; i++)
            {
                if (tail[i] < '0' || tail[i] > '9') return fileName;
            }

            string baseName = stem.Substring(0, space).TrimEnd() + extension;
            if (namesInTargetFolder != null && namesInTargetFolder.Contains(baseName)) return baseName;

            string sourceFolder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(sourceFolder)
                && File.Exists(Path.Combine(root, sourceFolder.Replace("\\", "/") + "/" + baseName)))
            {
                return baseName;
            }
            return fileName;
        }

        private static List<List<string>> SplitByContent(
            List<string> members,
            Dictionary<string, string> guidToPath,
            Dictionary<string, string> tokenCache,
            string root)
        {
            List<List<string>> result = new List<List<string>>();
            if (members == null || members.Count == 0) return result;
            if (members.Count == 1)
            {
                result.Add(new List<string> { members[0] });
                return result;
            }

            Dictionary<string, List<string>> byToken = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string path in members)
            {
                string token = GetContentToken(path, guidToPath, tokenCache, new HashSet<string>(StringComparer.OrdinalIgnoreCase), root, 0);
                if (!byToken.TryGetValue(token, out List<string> same))
                {
                    same = new List<string>();
                    byToken[token] = same;
                    result.Add(same);
                }
                same.Add(path);
            }
            return result;
        }

        private static string GetContentToken(
            string path,
            Dictionary<string, string> guidToPath,
            Dictionary<string, string> tokenCache,
            HashSet<string> visiting,
            string root,
            int depth)
        {
            if (tokenCache.TryGetValue(path, out string cached)) return cached;
            if (depth > 8 || !visiting.Add(path)) return "path:" + path;

            string token = "path:" + path;
            try
            {
                if (!IsModelFile(path))
                {
                    byte[] bytes = File.ReadAllBytes(Path.Combine(root, path));
                    if (IsYamlAsset(bytes))
                    {
                        string text = System.Text.Encoding.UTF8.GetString(bytes);
                        if (path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
                            text = NormalizeMaterialYamlForCompare(text);
                        string stem = Path.GetFileNameWithoutExtension(path);
                        text = System.Text.RegularExpressions.Regex.Replace(
                            text,
                            "^(\\s*m_Name: )" + System.Text.RegularExpressions.Regex.Escape(stem) + "[ \\t]*\\r?$",
                            "$1",
                            System.Text.RegularExpressions.RegexOptions.Multiline);
                        text = GuidReferencePattern.Replace(text, match =>
                        {
                            string guid = match.Groups[1].Value;
                            string referencedPath = ResolveContentGuidPath(guid, guidToPath);
                            if (string.IsNullOrEmpty(referencedPath)) return match.Value;
                            if (referencedPath.Equals(path, StringComparison.OrdinalIgnoreCase)) return "guid: self";
                            return "guid: " + GetContentToken(referencedPath, guidToPath, tokenCache, visiting, root, depth + 1);
                        });
                        token = "yaml:" + HashBytes(System.Text.Encoding.UTF8.GetBytes(text));
                    }
                    else
                    {
                        token = "bin:" + HashBytes(bytes) + TextureImportSignature(path);
                    }
                }
            }
            catch (Exception)
            {
                token = "path:" + path;
            }

            visiting.Remove(path);
            tokenCache[path] = token;
            return token;
        }

        private static string ResolveContentGuidPath(string guid, Dictionary<string, string> guidToPath)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            if (guidToPath != null && guidToPath.TryGetValue(guid, out string mapped) && !string.IsNullOrEmpty(mapped))
                return KaleidoAssetOrganizerHelpers.NormalizeAssetPath(mapped);

            string fromProject = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(fromProject) || AssetDatabase.IsValidFolder(fromProject)) return null;
            return KaleidoAssetOrganizerHelpers.NormalizeAssetPath(fromProject);
        }

        // Locked Poiyomi YAML swaps in a generated shader and lifts default textures into tags.
        private static string NormalizeMaterialYamlForCompare(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string[] raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            List<string> lines = new List<string>(raw.Length);
            Dictionary<string, string> strippedTex = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string[]> strippedScale = new Dictionary<string, string[]>(StringComparer.Ordinal);
            string originalShaderGuid = null;

            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i];
                string trimmed = line.Trim();
                if (TryParseStrippedTex(trimmed, out string prop, out string guid))
                {
                    strippedTex[prop] = guid;
                    continue;
                }
                if (TryParseStrippedScale(trimmed, out prop, out string[] scale))
                {
                    strippedScale[prop] = scale;
                    continue;
                }
                if (IsLockBookkeepingTag(trimmed))
                {
                    int indent = LeadingSpaces(line);
                    i++;
                    while (i < raw.Length)
                    {
                        string next = raw[i];
                        if (next.Trim().Length == 0)
                        {
                            i++;
                            continue;
                        }
                        if (LeadingSpaces(next) > indent)
                        {
                            i++;
                            continue;
                        }
                        i--;
                        break;
                    }
                    continue;
                }
                if (trimmed.StartsWith("OriginalShaderGUID:", StringComparison.Ordinal))
                {
                    originalShaderGuid = trimmed.Substring("OriginalShaderGUID:".Length).Trim();
                }
                lines.Add(line);
            }

            if (!string.IsNullOrEmpty(originalShaderGuid))
                ReplaceMaterialShaderGuid(lines, originalShaderGuid);
            ZeroShaderOptimizerFlag(lines);
            MoveLockedKeywords(lines);
            RestoreStrippedTextures(lines, strippedTex, strippedScale);
            return string.Join("\n", lines.ToArray());
        }

        private static bool TryParseStrippedTex(string trimmed, out string prop, out string guid)
        {
            prop = null;
            guid = null;
            const string prefix = "_stripped_tex_";
            if (!trimmed.StartsWith(prefix, StringComparison.Ordinal)) return false;
            int colon = trimmed.IndexOf(':');
            if (colon <= prefix.Length) return false;
            prop = trimmed.Substring(prefix.Length, colon - prefix.Length).Trim();
            guid = trimmed.Substring(colon + 1).Trim().ToLowerInvariant();
            return prop.Length > 1 && prop[0] == '_' && guid.Length == 32;
        }

        private static bool TryParseStrippedScale(string trimmed, out string prop, out string[] scale)
        {
            prop = null;
            scale = null;
            const string prefix = "_stripped_st_";
            if (!trimmed.StartsWith(prefix, StringComparison.Ordinal)) return false;
            int colon = trimmed.IndexOf(':');
            if (colon <= prefix.Length) return false;
            prop = trimmed.Substring(prefix.Length, colon - prefix.Length).Trim();
            string[] parts = trimmed.Substring(colon + 1).Trim().Split(',');
            if (prop.Length < 2 || prop[0] != '_' || parts.Length != 4) return false;
            for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
            scale = parts;
            return true;
        }

        private static bool IsLockBookkeepingTag(string trimmed)
        {
            if (trimmed.StartsWith("AllLockedGUIDS:", StringComparison.Ordinal)) return true;
            if (trimmed.StartsWith("thry_locked_rename_suffix:", StringComparison.Ordinal)) return true;
            if (trimmed.StartsWith("OriginalKeywords:", StringComparison.Ordinal)) return true;
            return trimmed.StartsWith("OriginalShader:", StringComparison.Ordinal)
                && !trimmed.StartsWith("OriginalShaderGUID:", StringComparison.Ordinal);
        }

        private static int LeadingSpaces(string line)
        {
            int count = 0;
            while (count < line.Length && line[count] == ' ') count++;
            return count;
        }

        private static void ReplaceMaterialShaderGuid(List<string> lines, string guid)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                int marker = line.IndexOf("m_Shader:", StringComparison.Ordinal);
                if (marker < 0) continue;
                int guidAt = line.IndexOf("guid:", marker, StringComparison.Ordinal);
                if (guidAt < 0) return;
                int start = guidAt + "guid:".Length;
                while (start < line.Length && line[start] == ' ') start++;
                int end = start;
                while (end < line.Length && IsHexChar(line[end])) end++;
                if (end - start != 32) return;
                lines[i] = line.Substring(0, start) + guid + line.Substring(end);
                return;
            }
        }

        private static bool IsHexChar(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }

        private static void ZeroShaderOptimizerFlag(List<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                int at = lines[i].IndexOf("_ShaderOptimizerEnabled:", StringComparison.Ordinal);
                if (at < 0) continue;
                int colon = lines[i].IndexOf(':', at);
                if (colon < 0) continue;
                lines[i] = lines[i].Substring(0, colon + 1) + " 0";
                return;
            }
        }

        private static void MoveLockedKeywords(List<string> lines)
        {
            List<string> rebuilt = new List<string>(lines.Count);
            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed == "m_ValidKeywords: []"
                    && i + 1 < lines.Count
                    && lines[i + 1].Trim() == "m_InvalidKeywords:")
                {
                    List<string> keywords = new List<string>();
                    int j = i + 2;
                    while (j < lines.Count && lines[j].TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    {
                        keywords.Add(lines[j]);
                        j++;
                    }
                    keywords.Sort(StringComparer.Ordinal);
                    string indent = lines[i].Substring(0, lines[i].Length - trimmed.Length);
                    rebuilt.Add(indent + "m_ValidKeywords:");
                    rebuilt.AddRange(keywords);
                    rebuilt.Add(indent + "m_InvalidKeywords: []");
                    i = j - 1;
                    continue;
                }
                if (trimmed == "m_ValidKeywords:")
                {
                    rebuilt.Add(lines[i]);
                    List<string> keywords = new List<string>();
                    int j = i + 1;
                    while (j < lines.Count && lines[j].TrimStart().StartsWith("- ", StringComparison.Ordinal))
                    {
                        keywords.Add(lines[j]);
                        j++;
                    }
                    keywords.Sort(StringComparer.Ordinal);
                    rebuilt.AddRange(keywords);
                    i = j - 1;
                    continue;
                }
                rebuilt.Add(lines[i]);
            }
            lines.Clear();
            lines.AddRange(rebuilt);
        }

        private static void RestoreStrippedTextures(
            List<string> lines,
            Dictionary<string, string> strippedTex,
            Dictionary<string, string[]> strippedScale)
        {
            if (strippedTex == null || strippedTex.Count == 0) return;
            List<string> names = new List<string>(strippedTex.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (string name in names)
            {
                if (HasMaterialTextureProperty(lines, name)) continue;
                string[] scale;
                if (strippedScale == null || !strippedScale.TryGetValue(name, out scale) || scale == null || scale.Length != 4)
                    scale = new[] { "1", "1", "0", "0" };
                int insertAt = FindTextureInsertLine(lines, name);
                if (insertAt < 0) continue;
                lines.Insert(insertAt, "        m_Offset: {x: " + scale[2] + ", y: " + scale[3] + "}");
                lines.Insert(insertAt, "        m_Scale: {x: " + scale[0] + ", y: " + scale[1] + "}");
                lines.Insert(insertAt, "        m_Texture: {fileID: 2800000, guid: " + strippedTex[name] + ", type: 3}");
                lines.Insert(insertAt, "    - " + name + ":");
            }
        }

        private static bool HasMaterialTextureProperty(List<string> lines, string name)
        {
            string needle = "- " + name + ":";
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].TrimStart().StartsWith(needle, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static int FindTextureInsertLine(List<string> lines, string name)
        {
            int texStart = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Trim() == "m_TexEnvs:")
                {
                    texStart = i;
                    break;
                }
            }
            if (texStart < 0) return -1;

            for (int i = texStart + 1; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (LeadingSpaces(lines[i]) <= 4 && trimmed.StartsWith("m_", StringComparison.Ordinal)) return i;
                if (!trimmed.StartsWith("- ", StringComparison.Ordinal) || !trimmed.EndsWith(":", StringComparison.Ordinal))
                    continue;
                string prop = trimmed.Substring(2, trimmed.Length - 3);
                if (string.Compare(prop, name, StringComparison.Ordinal) > 0) return i;
            }
            return -1;
        }

        private static bool IsYamlAsset(byte[] bytes)
        {
            return bytes != null && bytes.Length >= 5
                && bytes[0] == (byte)'%' && bytes[1] == (byte)'Y' && bytes[2] == (byte)'A'
                && bytes[3] == (byte)'M' && bytes[4] == (byte)'L';
        }

        private static string HashBytes(byte[] bytes)
        {
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                return BitConverter.ToString(md5.ComputeHash(bytes)).Replace("-", string.Empty);
            }
        }

        private static string TextureImportSignature(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return string.Empty;
            return "|" + importer.textureType + "|" + importer.textureShape + "|" + importer.sRGBTexture
                + "|" + importer.alphaSource + "|" + importer.alphaIsTransparency + "|" + importer.mipmapEnabled
                + "|" + importer.isReadable + "|" + importer.wrapMode + "|" + importer.filterMode
                + "|" + importer.maxTextureSize + "|" + importer.textureCompression + "|" + importer.crunchedCompression
                + "|" + importer.npotScale;
        }

        private static int ChoosePrimaryGroup(List<List<string>> groups, string desired, HashSet<string> directReferencedPaths)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                foreach (string path in groups[i])
                {
                    if (directReferencedPaths != null && directReferencedPaths.Contains(path)) return i;
                }
            }
            for (int i = 0; i < groups.Count; i++)
            {
                foreach (string path in groups[i])
                {
                    if (string.Equals(Path.GetFileName(path), desired, StringComparison.OrdinalIgnoreCase)) return i;
                }
            }
            return 0;
        }

        private static string ChooseCopyRepresentative(List<string> members, string outputFileName, HashSet<string> directReferencedPaths)
        {
            foreach (string path in members)
            {
                if (directReferencedPaths != null && directReferencedPaths.Contains(path)) return path;
            }
            if (!string.IsNullOrEmpty(outputFileName))
            {
                foreach (string path in members)
                {
                    if (string.Equals(Path.GetFileName(path), outputFileName, StringComparison.OrdinalIgnoreCase)) return path;
                }
            }
            return members[0];
        }

        private static void AssignCopyGroup(
            List<string> members,
            string outputFileName,
            HashSet<string> directReferencedPaths,
            Dictionary<string, string> canonical,
            Dictionary<string, string> outputFileNames)
        {
            string representative = ChooseCopyRepresentative(members, outputFileName, directReferencedPaths);
            foreach (string path in members)
            {
                canonical[path] = representative;
                outputFileNames[path] = outputFileName;
            }
        }

        private static string ReserveCopyName(string folderFull, string preferredName, string fallbackName, HashSet<string> reserved, string root)
        {
            string candidate = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(folderFull + "/" + preferredName);
            if (!IsCopyNameTaken(candidate, reserved, root))
            {
                reserved.Add(candidate);
                return preferredName;
            }

            string stem = Path.GetFileNameWithoutExtension(fallbackName);
            string extension = Path.GetExtension(fallbackName);
            for (int number = 1; number < 1000; number++)
            {
                string name = stem + " " + number + extension;
                candidate = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(folderFull + "/" + name);
                if (IsCopyNameTaken(candidate, reserved, root)) continue;
                reserved.Add(candidate);
                return name;
            }
            return preferredName;
        }

        private static bool IsCopyNameTaken(string assetPath, HashSet<string> reserved, string root)
        {
            if (reserved.Contains(assetPath)) return true;
            string full = Path.Combine(root, assetPath);
            return File.Exists(full) || Directory.Exists(full);
        }

        private static HashSet<string> CollectDirectReferencedPaths(List<UnityEngine.Object> selected)
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected == null) return paths;

            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                AddResolvedAssetPath(obj, paths, null);

                GameObject go = obj as GameObject;
                if (go == null && obj is Component component) go = component.gameObject;
                if (go == null) continue;

                HarvestSerializedAssetReferences(go, paths);
                Component[] components = go.GetComponentsInChildren<Component>(true);
                if (components != null)
                {
                    foreach (Component comp in components)
                    {
                        if (comp != null) HarvestSerializedAssetReferences(comp, paths);
                    }
                }

                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers == null) continue;
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null) continue;
                    Material[] materials;
                    try
                    {
                        materials = renderer.sharedMaterials;
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (materials == null) continue;
                    foreach (Material material in materials)
                    {
                        if (material == null) continue;
                        AddAssetPath(AssetDatabase.GetAssetPath(material), paths);
                    }
                }
            }

            return paths;
        }

        private static void KeepMovedSourcesIfStillReferenced(
            HashSet<string> originalsToDelete,
            HashSet<string> copiedDestinations,
            List<string> logEntries)
        {
            if (originalsToDelete == null || originalsToDelete.Count == 0) return;

            HashSet<string> stillReferenced = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectDiskReferencesToMovedSources(originalsToDelete, copiedDestinations, stillReferenced);
            CollectLoadedSceneReferencesToMovedSources(originalsToDelete, stillReferenced);

            if (stillReferenced.Count == 0) return;

            foreach (string path in stillReferenced)
            {
                if (!originalsToDelete.Remove(path)) continue;
                if (logEntries != null) logEntries.Add("Kept moved source still referenced by another organize or asset: " + path);
            }
        }

        private static void CollectDiskReferencesToMovedSources(
            HashSet<string> originalsToDelete,
            HashSet<string> copiedDestinations,
            HashSet<string> stillReferenced)
        {
            string[] objectGuids = AssetDatabase.FindAssets("t:Object", new[] { "Assets" });
            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            string[] guids = new string[objectGuids.Length + sceneGuids.Length];
            objectGuids.CopyTo(guids, 0);
            sceneGuids.CopyTo(guids, objectGuids.Length);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) continue;
                if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) continue;
                if (originalsToDelete.Contains(path)) continue;
                if (copiedDestinations != null && copiedDestinations.Contains(path)) continue;
                if (!AssetReferencesMovedFiles(path, originalsToDelete)) continue;

                try
                {
                    foreach (string depPath in AssetDatabase.GetDependencies(path, true))
                    {
                        if (!string.IsNullOrEmpty(depPath) && originalsToDelete.Contains(depPath))
                        {
                            stillReferenced.Add(depPath);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static void CollectLoadedSceneReferencesToMovedSources(
            HashSet<string> originalsToDelete,
            HashSet<string> stillReferenced)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded) continue;
                GameObject[] roots = scene.GetRootGameObjects();
                if (roots == null) continue;
                foreach (GameObject root in roots)
                {
                    CollectObjectTreeReferencesToMovedSources(root, originalsToDelete, stillReferenced);
                }
            }
        }

        private static void CollectObjectTreeReferencesToMovedSources(
            GameObject root,
            HashSet<string> originalsToDelete,
            HashSet<string> stillReferenced)
        {
            if (root == null) return;
            CollectSerializedReferencesToMovedSources(root, originalsToDelete, stillReferenced);
            Component[] components = root.GetComponentsInChildren<Component>(true);
            if (components == null) return;
            foreach (Component comp in components)
            {
                if (comp != null) CollectSerializedReferencesToMovedSources(comp, originalsToDelete, stillReferenced);
            }
        }

        private static void CollectSerializedReferencesToMovedSources(
            UnityEngine.Object target,
            HashSet<string> originalsToDelete,
            HashSet<string> stillReferenced)
        {
            if (target == null || originalsToDelete == null || originalsToDelete.Count == 0) return;

            try
            {
                SerializedObject serializedObject = new SerializedObject(target);
                SerializedProperty property = serializedObject.GetIterator();
                bool enterChildren = true;
                while (property.Next(enterChildren))
                {
                    enterChildren = true;
                    try
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (property.name == "m_Script") continue;
                        UnityEngine.Object referenced = property.objectReferenceValue;
                        if (referenced == null || IsHierarchyReference(referenced)) continue;
                        string referencedPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(referenced));
                        if (!string.IsNullOrEmpty(referencedPath) && originalsToDelete.Contains(referencedPath))
                        {
                            stillReferenced.Add(referencedPath);
                        }
                    }
                    catch (Exception)
                    {
                        enterChildren = false;
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void DeleteMovedSourceAssets(HashSet<string> sourcePaths, string outputDirectory, List<string> logEntries)
        {
            if (sourcePaths == null || sourcePaths.Count == 0) return;

            foreach (string path in sourcePaths)
            {
                if (string.IsNullOrEmpty(path)) continue;
                if (KaleidoAssetOrganizerHelpers.IsSameOrInside(path, outputDirectory)) continue;
                if (AssetDatabase.LoadMainAssetAtPath(path) == null)
                {
                    logEntries.Add("Move source already gone: " + path);
                    continue;
                }

                if (AssetDatabase.DeleteAsset(path))
                {
                    logEntries.Add("Removed original after move: " + path);
                }
                else
                {
                    logEntries.Add("Could not remove original: " + path);
                    Debug.LogWarning("[KaleidoVR] Could not remove original after move: " + path);
                }
            }
        }

        private static HashSet<int> BuildProtectedInstanceIds(List<UnityEngine.Object> selected)
        {
            HashSet<int> ids = new HashSet<int>();
            if (selected == null) return ids;
            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                if (go == null)
                {
                    ids.Add(obj.GetInstanceID());
                    continue;
                }
                ids.Add(go.GetInstanceID());
                Transform[] transforms = go.GetComponentsInChildren<Transform>(true);
                if (transforms != null)
                {
                    foreach (Transform childTransform in transforms)
                    {
                        if (childTransform != null) ids.Add(childTransform.gameObject.GetInstanceID());
                    }
                }
                Component[] childComponents = go.GetComponentsInChildren<Component>(true);
                if (childComponents != null)
                {
                    foreach (Component childComponent in childComponents)
                    {
                        if (childComponent != null) ids.Add(childComponent.GetInstanceID());
                    }
                }
            }
            return ids;
        }

        private static HashSet<string> BuildProtectedAssetPaths(List<UnityEngine.Object> selected)
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected == null) return paths;
            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component component) go = component.gameObject;
                if (go != null)
                {
                    string path = ResolveGameObjectAssetPath(go);
                    if (!string.IsNullOrEmpty(path)) paths.Add(path);
                }
                string direct = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(direct)) paths.Add(KaleidoAssetOrganizerHelpers.NormalizeAssetPath(direct));
            }
            return paths;
        }

        private static bool IsProtectedObject(UnityEngine.Object obj, HashSet<int> protectedInstanceIds)
        {
            return obj != null && protectedInstanceIds != null && protectedInstanceIds.Contains(obj.GetInstanceID());
        }

        private static bool IsProtectedAssetPath(string path, HashSet<string> protectedAssetPaths)
        {
            path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);
            return !string.IsNullOrEmpty(path) && protectedAssetPaths != null && protectedAssetPaths.Contains(path);
        }

        private static HashSet<string> CollectProjectAssetPaths(List<UnityEngine.Object> selected, List<UnityEngine.Object> ignoreList, HashSet<GameObject> ignoredHierarchy, List<string> logEntries)
        {
            HashSet<string> assetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected == null) return assetPaths;
            if (ignoredHierarchy == null) ignoredHierarchy = new HashSet<GameObject>();

            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null || (ignoreList != null && ignoreList.Contains(obj))) continue;

                AddResolvedAssetPath(obj, assetPaths, logEntries);

                GameObject go = obj as GameObject;
                if (go == null && obj is Component component) go = component.gameObject;
                if (go == null) continue;
                if (ignoredHierarchy.Contains(go)) continue;

                string sourcePath = ResolveGameObjectAssetPath(go);
                if (!string.IsNullOrEmpty(sourcePath))
                {
                    AddAssetPath(sourcePath, assetPaths);
                    logEntries.Add("Resolved Hierarchy source: " + go.name + " -> " + sourcePath);
                }

                Component[] components = go.GetComponentsInChildren<Component>(true);
                List<UnityEngine.Object> harvestTargets = new List<UnityEngine.Object>();
                if (components != null)
                {
                    foreach (Component comp in components)
                    {
                        if (comp == null) continue;
                        if (ignoredHierarchy.Contains(comp.gameObject)) continue;
                        harvestTargets.Add(comp);
                    }
                }

                foreach (UnityEngine.Object target in harvestTargets)
                {
                    HarvestSerializedAssetReferences(target, assetPaths);
                }

                try
                {
                    if (harvestTargets.Count > 0)
                    {
                        foreach (UnityEngine.Object collected in EditorUtility.CollectDependencies(harvestTargets.ToArray()))
                        {
                            AddResolvedAssetPath(collected, assetPaths, null);
                        }
                    }
                }
                catch (Exception)
                {
                }
            }

            // FBX importer remaps and shader default textures are not used by the copy.
            Queue<string> pending = new Queue<string>(assetPaths);
            HashSet<string> expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (pending.Count > 0)
            {
                string current = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(pending.Dequeue());
                if (string.IsNullOrEmpty(current) || !expanded.Add(current)) continue;
                if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(current)) continue;
                if (IsModelFile(current) || current.EndsWith(".shader", StringComparison.OrdinalIgnoreCase)) continue;

                string[] directDependencies;
                try
                {
                    directDependencies = AssetDatabase.GetDependencies(current, false);
                }
                catch (Exception)
                {
                    continue;
                }
                if (directDependencies == null) continue;

                bool currentIsPrefab = current.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
                foreach (string depPath in directDependencies)
                {
                    string dep = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(depPath);
                    if (string.IsNullOrEmpty(dep) || dep.Equals(current, StringComparison.OrdinalIgnoreCase)) continue;
                    if (IsModelFile(dep))
                    {
                        // Prefab meshes come from the Hierarchy so Ignore List objects stay out.
                        if (!currentIsPrefab) AddAssetPath(dep, assetPaths);
                        continue;
                    }
                    AddAssetPath(dep, assetPaths);
                    pending.Enqueue(dep);
                }
            }

            PruneAssetsUniqueToIgnoredHierarchy(assetPaths, selected, ignoredHierarchy, ignoreList, logEntries);
            logEntries.Add("Project assets resolved: " + assetPaths.Count);
            return assetPaths;
        }

        private static HashSet<string> CollectMenuIconPaths(IEnumerable<string> assetPaths)
        {
            HashSet<string> icons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (assetPaths == null) return icons;

            Type menuType = FindTypeByFullName("VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu");
            Queue<string> menusToWalk = new Queue<string>();
            HashSet<string> walked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in assetPaths)
            {
                if (IsExpressionsMenuPath(path, menuType))
                    menusToWalk.Enqueue(KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path));
            }

            while (menusToWalk.Count > 0)
            {
                string menuPath = menusToWalk.Dequeue();
                if (string.IsNullOrEmpty(menuPath) || !walked.Add(menuPath)) continue;
                if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(menuPath)) continue;

                UnityEngine.Object menu = AssetDatabase.LoadMainAssetAtPath(menuPath);
                if (menu == null) continue;

                SerializedObject serializedMenu = new SerializedObject(menu);
                SerializedProperty controls = serializedMenu.FindProperty("controls");
                if (controls == null || !controls.isArray) continue;

                for (int i = 0; i < controls.arraySize; i++)
                {
                    SerializedProperty control = controls.GetArrayElementAtIndex(i);
                    if (control == null) continue;

                    SerializedProperty iconProp = control.FindPropertyRelative("icon");
                    if (iconProp != null && iconProp.propertyType == SerializedPropertyType.ObjectReference
                        && iconProp.objectReferenceValue != null)
                    {
                        string iconPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(
                            AssetDatabase.GetAssetPath(iconProp.objectReferenceValue));
                        if (!string.IsNullOrEmpty(iconPath) && !KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(iconPath))
                            icons.Add(iconPath);
                    }

                    SerializedProperty subMenuProp = control.FindPropertyRelative("subMenu");
                    if (subMenuProp != null && subMenuProp.objectReferenceValue != null)
                    {
                        string subPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(
                            AssetDatabase.GetAssetPath(subMenuProp.objectReferenceValue));
                        if (!string.IsNullOrEmpty(subPath))
                            menusToWalk.Enqueue(subPath);
                    }
                }
            }

            return icons;
        }

        private static bool IsExpressionsMenuPath(string path, Type menuType)
        {
            if (string.IsNullOrEmpty(path)) return false;
            UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(path);
            if (main == null) return false;
            if (menuType != null && menuType.IsAssignableFrom(main.GetType())) return true;
            return KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, main, main) == "VRCExpressionsMenu";
        }

        private static HashSet<string> CollectMaskTexturePaths(IEnumerable<string> assetPaths)
        {
            HashSet<string> masks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (assetPaths == null) return masks;

            foreach (string path in assetPaths)
            {
                if (string.IsNullOrEmpty(path) || KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || !IsLilToonOrPoiyomiMaterial(material)) continue;

                string[] propertyNames;
                try
                {
                    propertyNames = material.GetTexturePropertyNames();
                }
                catch (Exception)
                {
                    continue;
                }
                if (propertyNames == null) continue;

                foreach (string propertyName in propertyNames)
                {
                    if (string.IsNullOrEmpty(propertyName)
                        || propertyName.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    Texture texture;
                    try
                    {
                        texture = material.GetTexture(propertyName);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (texture == null) continue;

                    string texturePath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(texture));
                    if (!string.IsNullOrEmpty(texturePath) && !KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(texturePath))
                        masks.Add(texturePath);
                }
            }

            return masks;
        }

        private static HashSet<string> CollectMatcapTexturePaths(IEnumerable<string> assetPaths)
        {
            HashSet<string> matcaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (assetPaths == null) return matcaps;

            foreach (string path in assetPaths)
            {
                if (string.IsNullOrEmpty(path) || KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || !IsLilToonOrPoiyomiMaterial(material)) continue;

                string[] propertyNames;
                try
                {
                    propertyNames = material.GetTexturePropertyNames();
                }
                catch (Exception)
                {
                    continue;
                }
                if (propertyNames == null) continue;

                foreach (string propertyName in propertyNames)
                {
                    if (!IsMatcapTextureProperty(propertyName)) continue;

                    Texture texture;
                    try
                    {
                        texture = material.GetTexture(propertyName);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (texture == null) continue;

                    string texturePath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(texture));
                    if (!string.IsNullOrEmpty(texturePath) && !KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(texturePath))
                        matcaps.Add(texturePath);
                }
            }

            return matcaps;
        }

        private static bool IsMatcapTextureProperty(string propertyName)
        {
            if (string.IsNullOrEmpty(propertyName)) return false;
            if (propertyName.IndexOf("Matcap", StringComparison.OrdinalIgnoreCase) < 0
                && propertyName.IndexOf("MatCap", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }
            return propertyName.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static HashSet<string> CollectNormalTexturePaths(IEnumerable<string> assetPaths)
        {
            HashSet<string> normals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (assetPaths == null) return normals;

            foreach (string path in assetPaths)
            {
                if (string.IsNullOrEmpty(path) || KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || !IsLilToonOrPoiyomiMaterial(material)) continue;

                string[] propertyNames;
                try
                {
                    propertyNames = material.GetTexturePropertyNames();
                }
                catch (Exception)
                {
                    continue;
                }
                if (propertyNames == null) continue;

                foreach (string propertyName in propertyNames)
                {
                    if (!IsNormalTextureProperty(propertyName)) continue;

                    Texture texture;
                    try
                    {
                        texture = material.GetTexture(propertyName);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (texture == null) continue;

                    string texturePath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(texture));
                    if (!string.IsNullOrEmpty(texturePath) && !KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(texturePath))
                        normals.Add(texturePath);
                }
            }

            return normals;
        }

        private static bool IsNormalTextureProperty(string propertyName)
        {
            if (string.IsNullOrEmpty(propertyName)) return false;
            if (propertyName.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return propertyName.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0
                || propertyName.IndexOf("Bump", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsLilToonOrPoiyomiMaterial(Material material)
        {
            if (material == null) return false;
            if (IsPoiyomiMaterial(material)) return true;
            return IsLilToonMaterial(material);
        }

        private static bool IsLilToonMaterial(Material material)
        {
            if (material == null || material.shader == null) return false;
            string shaderName = material.shader.name;
            if (string.IsNullOrEmpty(shaderName)) return false;
            return shaderName.IndexOf("lilToon", StringComparison.OrdinalIgnoreCase) >= 0
                || shaderName.IndexOf("Hidden/lil", StringComparison.OrdinalIgnoreCase) >= 0
                || shaderName.StartsWith("_lil/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSelectionAlreadyInOutput(List<UnityEngine.Object> selected, string outputDirectory)
        {
            if (selected == null) return false;
            foreach (UnityEngine.Object obj in selected)
            {
                GameObject go = obj as GameObject;
                if (go == null && obj is Component component) go = component.gameObject;
                string path = go != null ? ResolveGameObjectAssetPath(go) : AssetDatabase.GetAssetPath(obj);
                if (KaleidoAssetOrganizerHelpers.IsSameOrInside(path, outputDirectory)) return true;
            }
            return false;
        }

        private static int CompareTransferOrder(string a, string b)
        {
            int rankCmp = TransferRank(a).CompareTo(TransferRank(b));
            if (rankCmp != 0) return rankCmp;
            return StringComparer.OrdinalIgnoreCase.Compare(a, b);
        }

        private static int TransferRank(string path)
        {
            if (string.IsNullOrEmpty(path)) return 0;
            if (IsModelFile(path) || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) return 2;
            if (path.EndsWith(".controller", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".overrideController", StringComparison.OrdinalIgnoreCase)) return 1;
            return 0;
        }

        private static bool IsModelFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".blend", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase);
        }

        private static void RemapModelImporterMaterials(string modelPath, List<string> logEntries)
        {
            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) return;
            try
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
                if (logEntries != null) logEntries.Add("FBX material extract disabled: " + modelPath);
            }
            catch (Exception ex)
            {
                if (logEntries != null) logEntries.Add("FBX importer update skipped: " + modelPath + " (" + ex.Message + ")");
            }
        }

        private static string ResolveGameObjectAssetPath(GameObject go)
        {
            if (go == null) return null;

            string path = AssetDatabase.GetAssetPath(go);
            if (!string.IsNullOrEmpty(path)) return KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);

            try
            {
                path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (!string.IsNullOrEmpty(path)) return KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);
            }
            catch (Exception)
            {
            }

            UnityEngine.Object source = SafeGetPrefabAssetSource(go);
            path = AssetDatabase.GetAssetPath(source);
            if (!string.IsNullOrEmpty(path)) return KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);

            return null;
        }

        private static void AddResolvedAssetPath(UnityEngine.Object obj, HashSet<string> assetPaths, List<string> logEntries)
        {
            if (obj == null) return;

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path) && obj is GameObject go)
            {
                path = ResolveGameObjectAssetPath(go);
            }
            else if (string.IsNullOrEmpty(path) && obj is Component component)
            {
                path = ResolveGameObjectAssetPath(component.gameObject);
            }

            if (string.IsNullOrEmpty(path) && obj is GameObject or Component)
            {
                UnityEngine.Object source = SafeGetPrefabAssetSource(obj);
                path = AssetDatabase.GetAssetPath(source);
            }

            AddAssetPath(path, assetPaths);
        }

        private static void AddAssetPath(string path, HashSet<string> assetPaths)
        {
            path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);
            if (string.IsNullOrEmpty(path)) return;
            if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) return;
            if (!KaleidoAssetOrganizerHelpers.IsInsideAssets(path)) return;
            assetPaths.Add(path);
        }

        private enum AssetHarvestMode
        {
            All,
            MeshAndModelOnly,
            MaterialFamilyOnly
        }

        private static void HarvestSerializedAssetReferences(UnityEngine.Object target, HashSet<string> assetPaths)
        {
            HarvestSerializedAssetReferences(target, assetPaths, AssetHarvestMode.All);
        }

        private static void HarvestSerializedAssetReferences(UnityEngine.Object target, HashSet<string> assetPaths, AssetHarvestMode mode)
        {
            if (target == null) return;

            if (mode == AssetHarvestMode.All)
            {
                AddResolvedAssetPath(target, assetPaths, null);
            }
            else if (ShouldHarvestReferencedObject(target, mode))
            {
                AddResolvedAssetPath(target, assetPaths, null);
            }

            try
            {
                SerializedObject serializedObject = new SerializedObject(target);
                SerializedProperty property = serializedObject.GetIterator();
                bool enterChildren = true;
                while (property.Next(enterChildren))
                {
                    enterChildren = true;
                    try
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (property.name == "m_Script") continue;
                        UnityEngine.Object referenced = property.objectReferenceValue;
                        if (referenced == null) continue;
                        if (!ShouldHarvestReferencedObject(referenced, mode)) continue;
                        AddResolvedAssetPath(referenced, assetPaths, null);
                    }
                    catch (Exception)
                    {
                        enterChildren = false;
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static bool ShouldHarvestReferencedObject(UnityEngine.Object obj, AssetHarvestMode mode)
        {
            if (obj == null) return false;
            if (mode == AssetHarvestMode.All) return true;
            if (mode == AssetHarvestMode.MeshAndModelOnly) return IsMeshOrModelReference(obj);
            if (mode == AssetHarvestMode.MaterialFamilyOnly) return IsMaterialFamilyReference(obj);
            return true;
        }

        private static bool IsMeshOrModelReference(UnityEngine.Object obj)
        {
            if (obj == null) return false;
            if (obj is Mesh || obj is Avatar) return true;
            string path = AssetDatabase.GetAssetPath(obj);
            return IsModelFile(path);
        }

        private static bool IsMaterialFamilyReference(UnityEngine.Object obj)
        {
            if (obj == null) return false;
            if (obj is Material || obj is Texture) return true;
            return IsMaterialFamilyPath(AssetDatabase.GetAssetPath(obj));
        }

        private static bool IsMaterialFamilyPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(path);
            string typeName = KaleidoAssetOrganizerHelpers.AliasOrganizeType(
                KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, main, null));
            return typeName == "Material" || typeName == "Texture2D" || typeName == "Cubemap";
        }

        private static void PruneAssetsUniqueToIgnoredHierarchy(
            HashSet<string> assetPaths,
            List<UnityEngine.Object> selected,
            HashSet<GameObject> ignoredHierarchy,
            List<UnityEngine.Object> ignoreList,
            List<string> logEntries)
        {
            if (assetPaths == null || assetPaths.Count == 0) return;

            HashSet<string> ignoredFamily = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> keptFamily = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> selectedRoots = CollectSelectedModelAndPrefabPaths(selected);
            AddIgnoreListAssetPaths(ignoreList, ignoredFamily);

            if (selected != null && ignoreList != null && ignoreList.Count > 0)
            {
                if (ignoredHierarchy == null) ignoredHierarchy = new HashSet<GameObject>();
                foreach (UnityEngine.Object obj in selected)
                {
                    if (obj == null) continue;
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                    if (go == null) continue;

                    Component[] components = go.GetComponentsInChildren<Component>(true);
                    if (components == null) continue;
                    foreach (Component comp in components)
                    {
                        if (comp == null) continue;
                        if (ignoredHierarchy.Contains(comp.gameObject))
                        {
                            HarvestSerializedAssetReferences(comp, ignoredFamily, AssetHarvestMode.All);
                        }
                        else
                        {
                            HarvestSerializedAssetReferences(comp, keptFamily, AssetHarvestMode.All);
                        }
                    }
                }
            }

            // The selected avatar prefab/FBX references every child mesh. Expanding that
            // file would mark ignored materials as "kept" and copy them anyway.
            foreach (string rootPath in selectedRoots)
            {
                ignoredFamily.Remove(rootPath);
                keptFamily.Remove(rootPath);
            }

            ExpandDependencyClosure(ignoredFamily, selectedRoots);
            ExpandDependencyClosure(keptFamily, selectedRoots);

            List<string> remove = new List<string>();
            foreach (string path in assetPaths)
            {
                if (!ignoredFamily.Contains(path) || keptFamily.Contains(path)) continue;
                if (selectedRoots.Contains(path)) continue;
                remove.Add(path);
            }

            foreach (string path in remove)
            {
                assetPaths.Remove(path);
                if (logEntries != null) logEntries.Add("Ignored unique asset: " + path);
            }
        }

        private static HashSet<string> CollectSelectedModelAndPrefabPaths(List<UnityEngine.Object> selected)
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected == null) return paths;
            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                string path = go != null
                    ? ResolveGameObjectAssetPath(go)
                    : KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(obj));
                if (!string.IsNullOrEmpty(path)
                    && (IsModelFile(path) || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)))
                {
                    paths.Add(path);
                }

                if (go == null) continue;
                string modelPath = GetGameObjectModelPath(go);
                if (!string.IsNullOrEmpty(modelPath)
                    && (IsModelFile(modelPath) || modelPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)))
                {
                    paths.Add(modelPath);
                }
            }
            return paths;
        }

        private static void AddIgnoreListAssetPaths(List<UnityEngine.Object> ignoreList, HashSet<string> assetPaths)
        {
            if (ignoreList == null || assetPaths == null) return;

            foreach (UnityEngine.Object obj in ignoreList)
            {
                if (obj == null) continue;
                AddResolvedAssetPath(obj, assetPaths, null);

                GameObject go = obj as GameObject;
                if (go == null && obj is Component component) go = component.gameObject;
                if (go == null) continue;

                AddGameObjectModelPaths(go, assetPaths);
                HarvestSerializedAssetReferences(go, assetPaths, AssetHarvestMode.All);
                Component[] components = go.GetComponentsInChildren<Component>(true);
                if (components == null) continue;
                foreach (Component comp in components)
                {
                    if (comp != null) HarvestSerializedAssetReferences(comp, assetPaths, AssetHarvestMode.All);
                }
            }
        }

        private static void AddGameObjectModelPaths(GameObject go, HashSet<string> assetPaths)
        {
            if (go == null) return;

            Transform[] transforms = go.GetComponentsInChildren<Transform>(true);
            if (transforms == null) return;
            foreach (Transform transform in transforms)
            {
                if (transform == null) continue;
                string modelPath = GetGameObjectModelPath(transform.gameObject);
                if (!string.IsNullOrEmpty(modelPath)) AddAssetPath(modelPath, assetPaths);
            }
        }

        private static void ExpandDependencyClosure(HashSet<string> paths, HashSet<string> skipSeeds)
        {
            if (paths == null || paths.Count == 0) return;

            string[] seeds = new string[paths.Count];
            paths.CopyTo(seeds);
            foreach (string seedPath in seeds)
            {
                if (string.IsNullOrEmpty(seedPath) || KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(seedPath)) continue;
                if (IsModelFile(seedPath)) continue;
                if (skipSeeds != null && skipSeeds.Contains(seedPath)) continue;
                try
                {
                    foreach (string depPath in AssetDatabase.GetDependencies(seedPath, true))
                    {
                        if (IsModelFile(depPath)) continue;
                        if (skipSeeds != null && skipSeeds.Contains(depPath)) continue;
                        AddAssetPath(depPath, paths);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static UnityEngine.Object SafeGetPrefabAssetSource(UnityEngine.Object instanceOrAsset)
        {
            if (instanceOrAsset == null) return null;
            try
            {
                UnityEngine.Object original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(instanceOrAsset);
                if (original != null) return original;
            }
            catch (Exception)
            {
            }

            try
            {
                UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(instanceOrAsset);
                if (source != null) return source;
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static string SaveOrganizedScene(KaleidoAssetOrganizer window, GameObject workingRoot, string savedPrefabPath, string safePrefabName, Dictionary<string, string> copiedAssetsMap, List<string> logEntries, out bool consumedWorkingRoot)
        {
            consumedWorkingRoot = false;
            if (window == null) return null;

            string safeSceneName = KaleidoAssetOrganizerHelpers.SanitizeFileName(window.sceneName);
            if (string.IsNullOrEmpty(safeSceneName)) safeSceneName = KaleidoAssetOrganizer.SAMPLE_SCENE_NAME;

            string outputFolder = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(window.outputDirectory);
            if (!EnsureSingleAssetDirectory(outputFolder))
            {
                logEntries.Add("Scene folder create failed: " + outputFolder);
                return null;
            }

            string scenePath = $"{outputFolder}/{safeSceneName}.unity";
            if (AssetDatabase.LoadMainAssetAtPath(scenePath) != null)
            {
                scenePath = AssetDatabase.GenerateUniqueAssetPath(scenePath);
            }

            Scene organizedScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                GameObject sceneInstance = null;
                if (!string.IsNullOrEmpty(savedPrefabPath))
                {
                    GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(savedPrefabPath);
                    if (prefabAsset != null)
                    {
                        sceneInstance = PrefabUtility.InstantiatePrefab(prefabAsset, organizedScene) as GameObject;
                    }
                }

                if (sceneInstance == null && workingRoot != null)
                {
                    EditorSceneManager.MoveGameObjectToScene(workingRoot, organizedScene);
                    sceneInstance = workingRoot;
                    consumedWorkingRoot = true;
                }

                if (sceneInstance != null)
                {
                    sceneInstance.name = string.IsNullOrEmpty(safePrefabName) ? safeSceneName : safePrefabName;
                    int sceneMaterials;
                    RemapOrganizedObject(sceneInstance, copiedAssetsMap, null, out sceneMaterials);
                    if (sceneMaterials > 0 && logEntries != null)
                    {
                        logEntries.Add("Retargeted scene materials: " + sceneMaterials);
                    }
                }

                AddOrganizedSceneCamera(organizedScene);
                AddOrganizedSceneLight(organizedScene);
                OrderCameraLightAboveAvatars(organizedScene, sceneInstance);

                if (!EditorSceneManager.SaveScene(organizedScene, scenePath))
                {
                    logEntries.Add("Scene save failed: " + scenePath);
                    Debug.LogWarning("[KaleidoVR] Could not save organized scene: " + scenePath);
                    return null;
                }

                logEntries.Add("Scene saved: " + scenePath);
                return scenePath;
            }
            catch (Exception ex)
            {
                logEntries.Add("Scene save error: " + ex.Message);
                Debug.LogWarning("[KaleidoVR] Could not save organized scene: " + ex.Message);
                return null;
            }
            finally
            {
                if (organizedScene.IsValid())
                {
                    EditorSceneManager.CloseScene(organizedScene, true);
                }
            }
        }

        private static void RevealOutputDirectory(string outputDirectory)
        {
            string folderPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(outputDirectory);
            if (string.IsNullOrEmpty(folderPath)) return;

            EditorApplication.delayCall += () => ShowProjectFolderContents(folderPath);
        }

        private static void ShowProjectFolderContents(string folderPath)
        {
            DefaultAsset folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folderPath);
            if (folder == null) return;

            EditorUtility.FocusProjectWindow();
            if (TryShowFolderContentsInProjectWindow(folder)) return;

            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }

        private static bool TryShowFolderContentsInProjectWindow(DefaultAsset folder)
        {
            Type browserType = typeof(Editor).Assembly.GetType("UnityEditor.ProjectBrowser");
            if (browserType == null) return false;

            MethodInfo showFolder = FindShowFolderContentsMethod(browserType);
            if (showFolder == null) return false;

            UnityEngine.Object[] browsers = Resources.FindObjectsOfTypeAll(browserType);
            if (browsers == null || browsers.Length == 0)
            {
                EditorWindow.GetWindow(browserType);
                browsers = Resources.FindObjectsOfTypeAll(browserType);
            }
            if (browsers == null || browsers.Length == 0) return false;

            object folderId = CoerceShowFolderId(showFolder, folder.GetInstanceID());
            bool shown = false;
            foreach (UnityEngine.Object browser in browsers)
            {
                if (browser == null) continue;
                EnsureTwoColumnProjectBrowser(browser);
                try
                {
                    showFolder.Invoke(browser, new object[] { folderId, true });
                    shown = true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            return shown;
        }

        private static MethodInfo FindShowFolderContentsMethod(Type browserType)
        {
            foreach (MethodInfo method in browserType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.Name != "ShowFolderContents") continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 2 && parameters[1].ParameterType == typeof(bool)) return method;
            }

            return null;
        }

        private static object CoerceShowFolderId(MethodInfo showFolder, int folderInstanceId)
        {
            ParameterInfo[] parameters = showFolder.GetParameters();
            if (parameters.Length == 0 || parameters[0].ParameterType == typeof(int)) return folderInstanceId;

            Type idType = parameters[0].ParameterType;
            MethodInfo implicitFromInt = idType.GetMethod("op_Implicit", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(int) }, null);
            if (implicitFromInt != null) return implicitFromInt.Invoke(null, new object[] { folderInstanceId });

            try
            {
                return Activator.CreateInstance(idType, folderInstanceId);
            }
            catch (Exception)
            {
                return folderInstanceId;
            }
        }

        private static void EnsureTwoColumnProjectBrowser(UnityEngine.Object browser)
        {
            SerializedObject serialized = new SerializedObject(browser);
            SerializedProperty viewMode = serialized.FindProperty("m_ViewMode");
            if (viewMode != null && viewMode.enumValueIndex == 1) return;

            MethodInfo setTwoColumns = browser.GetType().GetMethod("SetTwoColumns", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (setTwoColumns != null) setTwoColumns.Invoke(browser, null);
        }

        private static void OrderSelectedScenesCameraLightAboveAvatars(List<UnityEngine.Object> selected)
        {
            if (selected == null) return;

            HashSet<int> orderedScenes = new HashSet<int>();
            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                if (go == null || EditorUtility.IsPersistent(go) || !go.scene.IsValid()) continue;
                if (!orderedScenes.Add(go.scene.handle)) continue;

                GameObject root = go.transform.root != null ? go.transform.root.gameObject : go;
                OrderCameraLightAboveAvatars(go.scene, root);
                EditorSceneManager.MarkSceneDirty(go.scene);
            }
        }

        private static void OrderCameraLightAboveAvatars(Scene scene, GameObject avatarRoot)
        {
            if (!scene.IsValid()) return;

            GameObject cameraRoot = null;
            GameObject lightRoot = null;
            GameObject[] roots = scene.GetRootGameObjects();
            foreach (GameObject root in roots)
            {
                if (root == null) continue;
                if (cameraRoot == null && (root.name == "Main Camera" || root.CompareTag("MainCamera")))
                {
                    cameraRoot = root;
                }
                else if (lightRoot == null && root.name == "Directional Light")
                {
                    lightRoot = root;
                }
                else if (lightRoot == null)
                {
                    Light light = root.GetComponent<Light>();
                    if (light != null && light.type == LightType.Directional) lightRoot = root;
                }
            }

            int index = 0;
            if (cameraRoot != null) cameraRoot.transform.SetSiblingIndex(index++);
            if (lightRoot != null) lightRoot.transform.SetSiblingIndex(index++);
            if (avatarRoot != null && avatarRoot.scene == scene && avatarRoot.transform.parent == null)
            {
                avatarRoot.transform.SetSiblingIndex(index);
            }
        }

        private static void AddOrganizedSceneCamera(Scene scene)
        {
            if (!scene.IsValid()) return;

            GameObject camGo = new GameObject("Main Camera");
            EditorSceneManager.MoveGameObjectToScene(camGo, scene);
            camGo.tag = "MainCamera";
            camGo.layer = 0;
            camGo.isStatic = false;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 0.71f, 17.73f), Quaternion.Euler(0f, 180f, 0f));
            camGo.transform.localScale = Vector3.one;

            Camera camera = camGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = ~0;
            camera.orthographic = false;
            camera.usePhysicalProperties = false;
            camera.fieldOfView = 5f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 1000f;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.depth = -1f;
            camera.renderingPath = RenderingPath.UsePlayerSettings;
            camera.targetTexture = null;
            camera.useOcclusionCulling = true;
            camera.allowDynamicResolution = false;
            camera.targetDisplay = 0;
            camera.stereoTargetEye = StereoTargetEyeMask.Both;
            camera.enabled = true;

            SerializedObject cameraSo = new SerializedObject(camera);
            SetSerializedEnum(cameraSo, "m_FOVAxisMode", 0);
            SetSerializedIntOrBool(cameraSo, "m_HDR", 2, true);
            SetSerializedIntOrBool(cameraSo, "m_AllowMSAA", 2, true);
            SetSerializedFloat(cameraSo, "m_StereoSeparation", 0.022f);
            SetSerializedFloat(cameraSo, "m_StereoConvergence", 10f);
            cameraSo.ApplyModifiedPropertiesWithoutUndo();

            AudioListener listener = camGo.AddComponent<AudioListener>();
            listener.enabled = true;
        }

        private static void AddOrganizedSceneLight(Scene scene)
        {
            if (!scene.IsValid()) return;

            GameObject lightGo = new GameObject("Directional Light");
            EditorSceneManager.MoveGameObjectToScene(lightGo, scene);
            lightGo.tag = "Untagged";
            lightGo.layer = 0;
            lightGo.isStatic = false;
            lightGo.transform.SetPositionAndRotation(new Vector3(0f, 3f, 0f), Quaternion.Euler(50f, -30f, 0f));
            lightGo.transform.localScale = Vector3.one;

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.useColorTemperature = false;
            light.color = Color.white;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.intensity = 1f;
            light.bounceIntensity = 1f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            light.shadowResolution = LightShadowResolution.FromQualitySettings;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            light.shadowNearPlane = 0.2f;
            light.cookie = null;
            light.cookieSize = 10f;
            light.flare = null;
            light.renderMode = LightRenderMode.Auto;
            light.cullingMask = ~0;
            light.enabled = true;

            SerializedObject lightSo = new SerializedObject(light);
            SetSerializedBool(lightSo, "m_DrawHalo", false);
            lightSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerializedEnum(SerializedObject so, string propertyName, int value)
        {
            if (so == null) return;
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null) property.intValue = value;
        }

        private static void SetSerializedFloat(SerializedObject so, string propertyName, float value)
        {
            if (so == null) return;
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null) property.floatValue = value;
        }

        private static void SetSerializedBool(SerializedObject so, string propertyName, bool value)
        {
            if (so == null) return;
            SerializedProperty property = so.FindProperty(propertyName);
            if (property != null) property.boolValue = value;
        }

        private static void SetSerializedIntOrBool(SerializedObject so, string propertyName, int intValue, bool boolValue)
        {
            if (so == null) return;
            SerializedProperty property = so.FindProperty(propertyName);
            if (property == null) return;
            if (property.propertyType == SerializedPropertyType.Boolean) property.boolValue = boolValue;
            else property.intValue = intValue;
        }

        private static string GetProjectRootPath()
        {
            string dataPath = Application.dataPath.Replace("\\", "/");
            if (dataPath.EndsWith("/Assets", StringComparison.OrdinalIgnoreCase))
            {
                return dataPath.Substring(0, dataPath.Length - "Assets".Length);
            }
            return Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
        }

        private static string GetOrganizerLogDirectory()
        {
            return Path.Combine(GetProjectRootPath(), "Logs", "KaleidoVR", "Organizer");
        }

        public static void ClearOrganizerLogs()
        {
            string logDir = GetOrganizerLogDirectory();
            string[] files = Directory.Exists(logDir)
                ? Directory.GetFiles(logDir, "*", SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();

            if (files.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "KaleidoVR Asset Organizer",
                    "There are no Organizer logs to clear.\n\nLogs are written to Logs/KaleidoVR/Organizer/ when you organize.",
                    "OK");
                return;
            }

            string fileWord = files.Length == 1 ? "log file" : "log files";
            bool confirmed = EditorUtility.DisplayDialog(
                "KaleidoVR Asset Organizer",
                "Delete " + files.Length + " Organizer " + fileWord + " from Logs/KaleidoVR/Organizer/?\n\nThis cannot be undone.",
                "Clear Logs",
                "Cancel");
            if (!confirmed) return;

            int deleted = 0;
            int failed = 0;
            foreach (string file in files)
            {
                try
                {
                    File.Delete(file);
                    deleted++;
                }
                catch (Exception)
                {
                    failed++;
                }
            }

            try
            {
                if (Directory.Exists(logDir) && Directory.GetFiles(logDir).Length == 0 && Directory.GetDirectories(logDir).Length == 0)
                {
                    Directory.Delete(logDir);
                }
            }
            catch (Exception)
            {
            }

            if (failed == 0)
            {
                EditorUtility.DisplayDialog(
                    "KaleidoVR Asset Organizer",
                    deleted == 1 ? "Cleared 1 Organizer log file." : "Cleared " + deleted + " Organizer log files.",
                    "OK");
            }
            else
            {
                EditorUtility.DisplayDialog(
                    "KaleidoVR Asset Organizer",
                    "Cleared " + deleted + " Organizer log file(s). " + failed + " could not be deleted (they may still be open).",
                    "OK");
            }
        }

        private static GameObject TryInstantiatePrefab(UnityEngine.Object prefabAsset)
        {
            if (prefabAsset == null) return null;
            try
            {
                return PrefabUtility.InstantiatePrefab(prefabAsset) as GameObject;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static GameObject InstantiateForPrefab(GameObject source, HashSet<int> protectedInstanceIds)
        {
            if (source == null) return null;

            GameObject instance = null;
            bool sourceIsPrefabAsset = PrefabUtility.IsPartOfPrefabAsset(source) && !PrefabUtility.IsPartOfPrefabInstance(source);
            if (sourceIsPrefabAsset)
            {
                instance = TryInstantiatePrefab(source);
            }

            if (instance == null || instance == source || IsProtectedObject(instance, protectedInstanceIds))
            {
                instance = UnityEngine.Object.Instantiate(source);
            }

            return instance;
        }

        private static void UnpackAllPrefabInstances(GameObject root, HashSet<int> protectedInstanceIds)
        {
            if (root == null) return;

            List<GameObject> instanceRoots = new List<GameObject>();
            HashSet<int> seen = new HashSet<int>();
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            if (transforms == null) return;
            foreach (Transform transform in transforms)
            {
                if (transform == null) continue;
                GameObject go = transform.gameObject;
                if (IsProtectedObject(go, protectedInstanceIds)) continue;
                if (!PrefabUtility.IsPartOfPrefabInstance(go)) continue;
                GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                if (instanceRoot == null) instanceRoot = go;
                if (!instanceRoot.transform.IsChildOf(root.transform) && instanceRoot != root) continue;
                if (!seen.Add(instanceRoot.GetInstanceID())) continue;
                instanceRoots.Add(instanceRoot);
            }

            instanceRoots.Sort((a, b) => GetHierarchyDepth(b).CompareTo(GetHierarchyDepth(a)));
            foreach (GameObject instanceRoot in instanceRoots)
            {
                if (instanceRoot == null || IsProtectedObject(instanceRoot, protectedInstanceIds)) continue;
                if (!PrefabUtility.IsPartOfPrefabInstance(instanceRoot)) continue;
                PrefabUtility.UnpackPrefabInstance(instanceRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
        }

        private static HashSet<GameObject> BuildIgnoredGameObjectSet(List<UnityEngine.Object> ignoreList, List<UnityEngine.Object> selected)
        {
            HashSet<GameObject> ignored = new HashSet<GameObject>();
            if (ignoreList == null) return ignored;

            List<GameObject> ignoreRoots = new List<GameObject>();
            foreach (UnityEngine.Object obj in ignoreList)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                if (go == null) continue;
                ignoreRoots.Add(go);
                AddHierarchyToSet(go, ignored);
            }

            if (selected == null || ignoreRoots.Count == 0) return ignored;

            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject avatar = obj as GameObject;
                if (avatar == null && obj is Component selectedComponent) avatar = selectedComponent.gameObject;
                if (avatar == null) continue;

                foreach (GameObject ignoreRoot in ignoreRoots)
                {
                    if (ignoreRoot == null) continue;
                    AddMatchingIgnoredDescendants(avatar, ignoreRoot, ignored);
                }
            }

            return ignored;
        }

        private static void AddMatchingIgnoredDescendants(GameObject avatar, GameObject ignored, HashSet<GameObject> ignoredSet)
        {
            if (avatar == null || ignored == null || ignoredSet == null) return;

            GameObject pathMatch = FindIgnoredObjectOnClone(avatar, avatar, ignored);
            if (pathMatch != null && pathMatch != avatar) AddHierarchyToSet(pathMatch, ignoredSet);

            string ignoredModel = GetGameObjectModelPath(ignored);
            if (string.IsNullOrEmpty(ignoredModel)) return;

            Transform[] transforms = avatar.GetComponentsInChildren<Transform>(true);
            if (transforms == null) return;
            foreach (Transform transform in transforms)
            {
                if (transform == null || transform.gameObject == avatar) continue;
                string childModel = GetGameObjectModelPath(transform.gameObject);
                if (string.IsNullOrEmpty(childModel)) continue;
                if (!childModel.Equals(ignoredModel, StringComparison.OrdinalIgnoreCase)) continue;
                AddHierarchyToSet(transform.gameObject, ignoredSet);
            }
        }

        private static void AddHierarchyToSet(GameObject root, HashSet<GameObject> set)
        {
            if (root == null || set == null) return;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            if (transforms == null) return;
            foreach (Transform transform in transforms)
            {
                if (transform != null) set.Add(transform.gameObject);
            }
        }

        private static string GetGameObjectModelPath(GameObject go)
        {
            if (go == null) return null;

            string direct = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(go));
            if (IsModelFile(direct) || direct.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                return direct;
            }

            SkinnedMeshRenderer skinned = go.GetComponent<SkinnedMeshRenderer>();
            if (skinned != null && skinned.sharedMesh != null)
            {
                string meshPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(skinned.sharedMesh));
                if (!string.IsNullOrEmpty(meshPath)) return meshPath;
            }

            MeshFilter filter = go.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                string meshPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(filter.sharedMesh));
                if (!string.IsNullOrEmpty(meshPath)) return meshPath;
            }

            MeshCollider collider = go.GetComponent<MeshCollider>();
            if (collider != null && collider.sharedMesh != null)
            {
                string meshPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(collider.sharedMesh));
                if (!string.IsNullOrEmpty(meshPath)) return meshPath;
            }

            return null;
        }

        private static void StripIgnoredObjectsFromOrganizedHierarchy(
            List<GameObject> clones,
            List<GameObject> sources,
            List<UnityEngine.Object> ignoreList,
            HashSet<int> protectedInstanceIds,
            List<string> logEntries)
        {
            if (clones == null || clones.Count == 0 || ignoreList == null) return;

            List<GameObject> ignoreRoots = new List<GameObject>();
            foreach (UnityEngine.Object obj in ignoreList)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component component) go = component.gameObject;
                if (go == null) continue;
                ignoreRoots.Add(go);
            }
            if (ignoreRoots.Count == 0) return;

            List<GameObject> toDestroy = new List<GameObject>();
            HashSet<int> destroyIds = new HashSet<int>();

            for (int i = 0; i < clones.Count; i++)
            {
                GameObject clone = clones[i];
                if (clone == null) continue;
                GameObject source = (sources != null && i < sources.Count) ? sources[i] : null;

                foreach (GameObject ignored in ignoreRoots)
                {
                    if (ignored == null) continue;
                    GameObject match = FindIgnoredObjectOnClone(clone, source, ignored);
                    if (match == null || match == clone) continue;
                    if (IsProtectedObject(match, protectedInstanceIds)) continue;
                    if (!destroyIds.Add(match.GetInstanceID())) continue;
                    toDestroy.Add(match);
                }
            }

            toDestroy.Sort((a, b) => GetHierarchyDepth(b).CompareTo(GetHierarchyDepth(a)));
            foreach (GameObject match in toDestroy)
            {
                if (match == null) continue;
                string removedName = match.name;
                UnityEngine.Object.DestroyImmediate(match);
                if (logEntries != null) logEntries.Add("Removed ignored object from organized hierarchy: " + removedName);
            }
        }

        private static GameObject FindIgnoredObjectOnClone(GameObject clone, GameObject source, GameObject ignored)
        {
            if (clone == null || ignored == null) return null;

            string relativePath = GetIgnoreRelativePath(ignored, source);
            if (!string.IsNullOrEmpty(relativePath))
            {
                Transform found = FindChildByPath(clone.transform, relativePath);
                if (found != null) return found.gameObject;
            }

            return FindUniqueNamedDescendant(clone, ignored.name);
        }

        private static string GetIgnoreRelativePath(GameObject ignored, GameObject source)
        {
            string path = TryRelativeHierarchyPath(source, ignored);
            if (path != null) return path;

            GameObject ignoredRoot = ignored.transform.root != null ? ignored.transform.root.gameObject : ignored;
            if (PrefabUtility.IsPartOfPrefabInstance(ignored))
            {
                GameObject outermost = PrefabUtility.GetOutermostPrefabInstanceRoot(ignored);
                if (outermost != null) ignoredRoot = outermost;
            }

            if (source != null)
            {
                string sourceAsset = ResolveGameObjectAssetPath(source);
                string ignoredAsset = ResolveGameObjectAssetPath(ignoredRoot);
                if (!string.IsNullOrEmpty(sourceAsset)
                    && !string.IsNullOrEmpty(ignoredAsset)
                    && sourceAsset.Equals(ignoredAsset, StringComparison.OrdinalIgnoreCase))
                {
                    path = TryRelativeHierarchyPath(ignoredRoot, ignored);
                    if (path != null) return path;
                }
            }

            return TryRelativeHierarchyPath(ignoredRoot, ignored);
        }

        private static string TryRelativeHierarchyPath(GameObject root, GameObject target)
        {
            if (root == null || target == null) return null;
            if (target == root) return string.Empty;
            if (!target.transform.IsChildOf(root.transform)) return null;

            List<string> parts = new List<string>();
            Transform current = target.transform;
            Transform stop = root.transform;
            while (current != null && current != stop)
            {
                parts.Add(current.name);
                current = current.parent;
            }
            if (current != stop) return null;
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static Transform FindChildByPath(Transform root, string relativePath)
        {
            if (root == null) return null;
            if (string.IsNullOrEmpty(relativePath)) return root;

            Transform current = root;
            string[] parts = relativePath.Split('/');
            foreach (string part in parts)
            {
                if (string.IsNullOrEmpty(part)) continue;
                Transform next = null;
                for (int i = 0; i < current.childCount; i++)
                {
                    Transform child = current.GetChild(i);
                    if (child != null && child.name == part)
                    {
                        next = child;
                        break;
                    }
                }
                if (next == null) return null;
                current = next;
            }
            return current;
        }

        private static GameObject FindUniqueNamedDescendant(GameObject root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name)) return null;

            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            if (transforms == null) return null;

            GameObject match = null;
            int count = 0;
            foreach (Transform transform in transforms)
            {
                if (transform == null || transform.gameObject == root) continue;
                if (transform.name != name) continue;
                match = transform.gameObject;
                count++;
                if (count > 1) return null;
            }
            return count == 1 ? match : null;
        }

        private static int GetHierarchyDepth(GameObject go)
        {
            if (go == null) return 0;
            int depth = 0;
            Transform current = go.transform;
            while (current != null)
            {
                depth++;
                current = current.parent;
            }
            return depth;
        }

        private static string FormatTransferObjectName(string objectName, bool isNew, string action)
        {
            if (string.IsNullOrEmpty(objectName)) objectName = "Avatar";
            if (string.IsNullOrEmpty(action)) action = "Copy";
            return StripTransferObjectSuffix(objectName) + " (" + (isNew ? "New " : "Old ") + action + ")";
        }

        private static string StripTransferObjectSuffix(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return objectName;
            if (objectName.EndsWith("(Clone)", StringComparison.Ordinal))
            {
                objectName = objectName.Substring(0, objectName.Length - "(Clone)".Length).TrimEnd();
            }
            string[] suffixes = { " (Old Copy)", " (Old Move)", " (Old Ignore)", " (New Copy)", " (New Move)", " (New Ignore)" };
            foreach (string suffix in suffixes)
            {
                if (objectName.EndsWith(suffix, StringComparison.Ordinal))
                {
                    return objectName.Substring(0, objectName.Length - suffix.Length);
                }
            }
            return objectName;
        }

        private static void RenameOriginalObjectsForTransfer(
            List<UnityEngine.Object> selected,
            HashSet<string> originalsToDelete,
            string action,
            List<string> logEntries)
        {
            if (selected == null) return;

            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;

                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                if (go == null) continue;

                if (EditorUtility.IsPersistent(go))
                {
                    string assetPath = AssetDatabase.GetAssetPath(go);
                    if (!string.IsNullOrEmpty(assetPath) && originalsToDelete != null && originalsToDelete.Contains(assetPath))
                    {
                        continue;
                    }
                }

                GameObject renameRoot = go;
                if (!EditorUtility.IsPersistent(go) && PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                    if (instanceRoot != null) renameRoot = instanceRoot;
                }

                string newName = FormatTransferObjectName(renameRoot.name, false, action);
                if (renameRoot.name == newName) continue;
                renameRoot.name = newName;
                EditorUtility.SetDirty(renameRoot);
                if (!EditorUtility.IsPersistent(renameRoot) && renameRoot.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(renameRoot.scene);
                }
                logEntries.Add("Renamed original object: " + newName);
            }
        }

        private static Dictionary<string, string> BuildMovedOnlyMap(Dictionary<string, string> copiedAssetsMap, HashSet<string> originalsToDelete)
        {
            Dictionary<string, string> moved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (copiedAssetsMap == null || originalsToDelete == null) return moved;

            foreach (string sourcePath in originalsToDelete)
            {
                if (string.IsNullOrEmpty(sourcePath)) continue;
                if (!copiedAssetsMap.TryGetValue(sourcePath, out string destPath) || string.IsNullOrEmpty(destPath)) continue;
                moved[sourcePath] = destPath;
            }

            return moved;
        }

        private static void RetargetProjectReferencesToMovedAssets(
            List<UnityEngine.Object> selected,
            Dictionary<string, string> copiedAssetsMap,
            Dictionary<string, string> movedOnlyMap,
            HashSet<string> originalsToDelete,
            HashSet<string> protectedAssetPaths,
            HashSet<string> leftoverPoiyomiToRelock,
            List<string> logEntries)
        {
            if (movedOnlyMap == null || movedOnlyMap.Count == 0) return;
            if (originalsToDelete == null || originalsToDelete.Count == 0) return;

            HashSet<string> leftoverPaths = CollectAssetsThatReferenceMoved(
                selected, copiedAssetsMap, originalsToDelete, movedOnlyMap, logEntries);
            if (leftoverPaths.Count == 0) return;

            List<Material> leftoverLocked = CollectLockedMaterialsAtPaths(leftoverPaths);
            leftoverLocked.RemoveAll(material => !MaterialReferencesMovedAssets(material, originalsToDelete));

            bool unlockedLeftover = leftoverLocked.Count == 0 || TryUnlockPoiyomiMaterials(leftoverLocked);
            if (leftoverLocked.Count > 0 && unlockedLeftover)
            {
                foreach (Material material in leftoverLocked)
                {
                    if (material == null) continue;
                    EditorUtility.SetDirty(material);
                    string unlockedPath = AssetDatabase.GetAssetPath(material);
                    if (!string.IsNullOrEmpty(unlockedPath) && leftoverPoiyomiToRelock != null)
                    {
                        leftoverPoiyomiToRelock.Add(unlockedPath);
                    }
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                logEntries.Add("Unlocked leftover Poiyomi materials to retarget moved textures: " + leftoverLocked.Count);
            }
            else if (leftoverLocked.Count > 0)
            {
                PreserveTexturesUsedByLockedMaterials(leftoverLocked, originalsToDelete, logEntries);
                logEntries.Add("Could not unlock leftover Poiyomi materials. Original textures they still use were not deleted.");
                Debug.LogWarning("[KaleidoVR] Leftover Poiyomi materials are locked and Thry ShaderOptimizer was not found. Their original textures were kept so they do not go missing.");
            }

            int retargeted = 0;
            foreach (string path in leftoverPaths)
            {
                if (string.IsNullOrEmpty(path)) continue;
                if (IsModelFile(path)) continue;
                if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    if (RetargetSceneAssetToMovedAssets(path, movedOnlyMap, logEntries)) retargeted++;
                    continue;
                }
                if (IsProtectedAssetPath(path, protectedAssetPaths) && !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                if (AssetDatabase.LoadMainAssetAtPath(path) == null) continue;

                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    if (RemapGameObjectAssetTree(path, movedOnlyMap))
                    {
                        retargeted++;
                        logEntries.Add("Retargeted leftover prefab references: " + path);
                    }
                    continue;
                }

                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                if (assets == null) continue;

                bool any = false;
                foreach (UnityEngine.Object asset in assets)
                {
                    if (asset == null) continue;
                    if (asset is Material lockedMat && IsPoiyomiLocked(lockedMat))
                    {
                        PreserveTexturesUsedByLockedMaterials(new List<Material> { lockedMat }, originalsToDelete, logEntries);
                        continue;
                    }
                    RemapSerializedReferences(asset, movedOnlyMap);
                    EditorUtility.SetDirty(asset);
                    any = true;
                }

                if (any)
                {
                    retargeted++;
                    logEntries.Add("Retargeted leftover source asset: " + path);
                }
            }

            if (retargeted > 0)
            {
                AssetDatabase.SaveAssets();
                logEntries.Add("Retargeted project references to moved files: " + retargeted);
            }
        }

        private static HashSet<string> CollectAssetsThatReferenceMoved(
            List<UnityEngine.Object> selected,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<string> originalsToDelete,
            Dictionary<string, string> movedOnlyMap,
            List<string> logEntries)
        {
            HashSet<string> leftoverPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (copiedAssetsMap != null)
            {
                foreach (string sourcePath in copiedAssetsMap.Keys)
                {
                    if (string.IsNullOrEmpty(sourcePath) || originalsToDelete.Contains(sourcePath)) continue;
                    leftoverPaths.Add(sourcePath);
                }
            }

            AddRendererMaterialPaths(selected, leftoverPaths, originalsToDelete);

            if (selected != null)
            {
                foreach (UnityEngine.Object obj in selected)
                {
                    if (obj == null) continue;
                    GameObject go = obj as GameObject;
                    if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                    if (go == null) continue;
                    string prefabPath = null;
                    try { prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go); } catch (Exception) { }
                    if (string.IsNullOrEmpty(prefabPath)) prefabPath = ResolveGameObjectAssetPath(go);
                    if (!string.IsNullOrEmpty(prefabPath)
                        && prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                        && !originalsToDelete.Contains(prefabPath))
                    {
                        leftoverPaths.Add(prefabPath);
                    }
                }
            }

            HashSet<string> skipDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (movedOnlyMap != null)
            {
                foreach (string destPath in movedOnlyMap.Values)
                {
                    if (!string.IsNullOrEmpty(destPath)) skipDestinations.Add(destPath);
                }
            }

            string[] objectGuids = AssetDatabase.FindAssets("t:Object", new[] { "Assets" });
            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            string[] guids = new string[objectGuids.Length + sceneGuids.Length];
            objectGuids.CopyTo(guids, 0);
            sceneGuids.CopyTo(guids, objectGuids.Length);
            int total = Mathf.Max(1, guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                if ((i % 64) == 0)
                {
                    EditorUtility.DisplayProgressBar(
                        "KaleidoVR Asset Organizer",
                        "Finding assets that still reference moved files...",
                        0.82f + (0.08f * i / total));
                }

                string path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) continue;
                if (KaleidoAssetOrganizerHelpers.ShouldIgnoreAsset(path)) continue;
                if (IsModelFile(path)) continue;
                if (originalsToDelete.Contains(path) || skipDestinations.Contains(path)) continue;
                if (!AssetReferencesMovedFiles(path, originalsToDelete)) continue;
                leftoverPaths.Add(path);
            }

            if (logEntries != null)
            {
                logEntries.Add("Assets still referencing moved files: " + leftoverPaths.Count);
            }
            return leftoverPaths;
        }

        private static bool AssetReferencesMovedFiles(string path, HashSet<string> originalsToDelete)
        {
            if (string.IsNullOrEmpty(path) || originalsToDelete == null || originalsToDelete.Count == 0) return false;
            try
            {
                foreach (string depPath in AssetDatabase.GetDependencies(path, true))
                {
                    if (!string.IsNullOrEmpty(depPath) && originalsToDelete.Contains(depPath)) return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static void RetargetLoadedScenesToMovedAssets(
            Dictionary<string, string> movedOnlyMap,
            HashSet<int> skipPrefabOnIds,
            HashSet<string> skipPrefabPaths,
            List<string> logEntries)
        {
            if (movedOnlyMap == null || movedOnlyMap.Count == 0) return;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded) continue;
                GameObject[] roots = scene.GetRootGameObjects();
                if (roots == null) continue;
                foreach (GameObject root in roots)
                {
                    if (root != null) RemapGameObjectTree(root, movedOnlyMap, skipPrefabOnIds, skipPrefabPaths);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (logEntries != null && !string.IsNullOrEmpty(scene.path))
                {
                    logEntries.Add("Retargeted open scene references: " + scene.path);
                }
            }
        }

        private static bool RetargetSceneAssetToMovedAssets(string scenePath, Dictionary<string, string> movedOnlyMap, List<string> logEntries)
        {
            if (string.IsNullOrEmpty(scenePath) || movedOnlyMap == null || movedOnlyMap.Count == 0) return false;

            bool alreadyLoaded = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !string.Equals(scene.path, scenePath, StringComparison.OrdinalIgnoreCase)) continue;
                alreadyLoaded = scene.isLoaded;
                break;
            }

            if (alreadyLoaded)
            {
                return true;
            }

            Scene opened;
            try
            {
                opened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            }
            catch (Exception ex)
            {
                if (logEntries != null) logEntries.Add("Could not open scene to retarget: " + scenePath + " (" + ex.Message + ")");
                return false;
            }

            if (!opened.IsValid() || !opened.isLoaded)
            {
                if (logEntries != null) logEntries.Add("Could not open scene to retarget: " + scenePath);
                return false;
            }

            try
            {
                GameObject[] roots = opened.GetRootGameObjects();
                if (roots != null)
                {
                    foreach (GameObject root in roots)
                    {
                        if (root != null) RemapGameObjectTree(root, movedOnlyMap);
                    }
                }
                EditorSceneManager.MarkSceneDirty(opened);
                EditorSceneManager.SaveScene(opened);
                if (logEntries != null) logEntries.Add("Retargeted organized scene: " + scenePath);
                return true;
            }
            finally
            {
                EditorSceneManager.CloseScene(opened, true);
            }
        }

        private static bool LockCopiedPoiyomiMaterials(IEnumerable<string> paths, List<string> logEntries)
        {
            if (paths == null) return true;

            List<Material> toLock = new List<Material>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path) || !seen.Add(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || !IsPoiyomiMaterial(material) || IsPoiyomiLocked(material)) continue;
                toLock.Add(material);
            }

            if (toLock.Count == 0) return true;

            LogThryOptimizer(logEntries);
            EditorUtility.DisplayProgressBar("KaleidoVR Asset Organizer", "Locking Poiyomi materials...", 0.96f);
            return ApplyPoiyomiLock(toLock, logEntries, "Locked Poiyomi materials after organize: ");
        }

        private static bool RelockPoiyomiMaterials(HashSet<string> unlockedPaths, List<string> logEntries)
        {
            if (unlockedPaths == null || unlockedPaths.Count == 0) return true;

            List<Material> toLock = CollectMaterialsAtPaths(unlockedPaths);
            toLock.RemoveAll(material => material == null || IsPoiyomiLocked(material));
            if (toLock.Count == 0) return true;

            LogThryOptimizer(logEntries);
            return ApplyPoiyomiLock(toLock, logEntries, "Re-locked Poiyomi materials after organize: ");
        }

        private static bool ApplyPoiyomiLock(List<Material> toLock, List<string> logEntries, string successPrefix)
        {
            if (TryLockPoiyomiMaterials(toLock))
            {
                foreach (Material material in toLock)
                {
                    if (material != null) EditorUtility.SetDirty(material);
                }
                AssetDatabase.SaveAssets();

                int locked = 0;
                int stillOpen = 0;
                foreach (Material material in toLock)
                {
                    if (material == null) continue;
                    if (IsPoiyomiLocked(material)) locked++;
                    else stillOpen++;
                }

                if (logEntries != null)
                {
                    if (stillOpen == 0) logEntries.Add(successPrefix + locked);
                    else logEntries.Add(successPrefix + locked + ". Still unlocked: " + stillOpen);
                }
                return stillOpen == 0;
            }

            if (logEntries != null) logEntries.Add("Could not lock Poiyomi materials.");
            Debug.LogWarning("[KaleidoVR] Could not lock Poiyomi materials. Thry ShaderOptimizer was not found or lock failed.");
            return false;
        }

        private static List<Material> CollectMaterialsAtPaths(HashSet<string> paths)
        {
            List<Material> materials = new List<Material>();
            if (paths == null) return materials;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path) || !seen.Add(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material != null) materials.Add(material);
            }
            return materials;
        }

        private static bool MaterialReferencesMovedAssets(Material material, HashSet<string> originalsToDelete)
        {
            if (material == null || originalsToDelete == null || originalsToDelete.Count == 0) return false;

            string materialPath = AssetDatabase.GetAssetPath(material);
            if (!string.IsNullOrEmpty(materialPath))
            {
                try
                {
                    foreach (string depPath in AssetDatabase.GetDependencies(materialPath, true))
                    {
                        if (originalsToDelete.Contains(depPath)) return true;
                    }
                }
                catch (Exception)
                {
                }
            }

            try
            {
                foreach (int nameId in material.GetTexturePropertyNameIDs())
                {
                    Texture texture = material.GetTexture(nameId);
                    if (texture == null) continue;
                    string texturePath = AssetDatabase.GetAssetPath(texture);
                    if (!string.IsNullOrEmpty(texturePath) && originalsToDelete.Contains(texturePath)) return true;
                }
            }
            catch (Exception)
            {
            }

            return false;
        }

        private static List<Material> CollectLockedMaterialsAtPaths(HashSet<string> paths)
        {
            List<Material> locked = new List<Material>();
            if (paths == null) return locked;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path) || !seen.Add(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (IsPoiyomiLocked(material)) locked.Add(material);
            }
            return locked;
        }

        private static void PreserveTexturesUsedByLockedMaterials(List<Material> lockedMaterials, HashSet<string> originalsToDelete, List<string> logEntries)
        {
            if (lockedMaterials == null || originalsToDelete == null || originalsToDelete.Count == 0) return;

            foreach (Material material in lockedMaterials)
            {
                if (material == null) continue;

                string materialPath = AssetDatabase.GetAssetPath(material);
                if (!string.IsNullOrEmpty(materialPath))
                {
                    try
                    {
                        foreach (string depPath in AssetDatabase.GetDependencies(materialPath, true))
                        {
                            KeepMovedTextureIfNeeded(depPath, originalsToDelete, logEntries);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }

                try
                {
                    foreach (int nameId in material.GetTexturePropertyNameIDs())
                    {
                        Texture texture = material.GetTexture(nameId);
                        if (texture == null) continue;
                        KeepMovedTextureIfNeeded(AssetDatabase.GetAssetPath(texture), originalsToDelete, logEntries);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static void KeepMovedTextureIfNeeded(string path, HashSet<string> originalsToDelete, List<string> logEntries)
        {
            path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(path);
            if (string.IsNullOrEmpty(path) || originalsToDelete == null) return;
            if (!originalsToDelete.Contains(path)) return;
            if (!IsTextureFamilyPath(path)) return;
            originalsToDelete.Remove(path);
            if (logEntries != null) logEntries.Add("Kept original texture used by locked Poiyomi material: " + path);
        }

        private static bool IsTextureFamilyPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(path);
            string typeName = KaleidoAssetOrganizerHelpers.AliasOrganizeType(
                KaleidoAssetOrganizerHelpers.ResolveExportTypeName(path, main, null));
            return typeName == "Texture2D" || typeName == "Cubemap";
        }

        private static void AddRendererMaterialPaths(List<UnityEngine.Object> selected, HashSet<string> leftoverPaths, HashSet<string> originalsToDelete)
        {
            if (selected == null || leftoverPaths == null) return;

            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                if (go == null) continue;

                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers == null) continue;
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null) continue;
                    Material[] materials = renderer.sharedMaterials;
                    if (materials == null) continue;
                    foreach (Material material in materials)
                    {
                        if (material == null) continue;
                        string path = AssetDatabase.GetAssetPath(material);
                        if (string.IsNullOrEmpty(path)) continue;
                        if (originalsToDelete != null && originalsToDelete.Contains(path)) continue;
                        leftoverPaths.Add(path);
                    }
                }
            }
        }

        private static void RetargetOriginalsToNewAssets(
            List<UnityEngine.Object> selected,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<string> originalsToDelete,
            HashSet<string> selectedMovedPrefabPaths,
            List<LeftoverOriginalPrefab> leftoverOriginalPrefabs,
            List<string> logEntries)
        {
            if (selected == null || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return;

            for (int i = 0; i < selected.Count; i++)
            {
                UnityEngine.Object obj = selected[i];
                if (obj == null) continue;

                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;

                if (go != null && !EditorUtility.IsPersistent(go))
                {
                    GameObject remapRoot = go;
                    if (PrefabUtility.IsPartOfPrefabInstance(go))
                    {
                        GameObject instanceRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                        if (instanceRoot == null) instanceRoot = go;
                        string prefabPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(
                            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot));
                        string leftoverPrefabPath = prefabPath;
                        bool originalPrefabMoved = !string.IsNullOrEmpty(prefabPath)
                            && originalsToDelete != null
                            && originalsToDelete.Contains(prefabPath);
                        if (!originalPrefabMoved && selectedMovedPrefabPaths != null && copiedAssetsMap != null)
                        {
                            foreach (string movedPrefab in selectedMovedPrefabPaths)
                            {
                                if (copiedAssetsMap.TryGetValue(movedPrefab, out string destPrefab)
                                    && !string.IsNullOrEmpty(destPrefab)
                                    && destPrefab.Equals(prefabPath, StringComparison.OrdinalIgnoreCase))
                                {
                                    originalPrefabMoved = true;
                                    leftoverPrefabPath = movedPrefab;
                                    break;
                                }
                            }
                        }
                        bool originalPrefabStays = !string.IsNullOrEmpty(prefabPath) && !originalPrefabMoved;
                        if (originalPrefabStays)
                        {
                            RemapGameObjectAssetTree(prefabPath, copiedAssetsMap);
                            RemapGameObjectTree(instanceRoot, copiedAssetsMap);
                            EditorUtility.SetDirty(instanceRoot);
                            if (instanceRoot.scene.IsValid()) EditorSceneManager.MarkSceneDirty(instanceRoot.scene);
                            logEntries.Add("Kept original prefab connection and retargeted component references: " + prefabPath);
                            continue;
                        }

                        if (originalPrefabMoved)
                        {
                            PrefabUtility.UnpackPrefabInstance(instanceRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                            remapRoot = instanceRoot;
                            if (leftoverOriginalPrefabs != null
                                && leftoverPrefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                            {
                                leftoverOriginalPrefabs.Add(new LeftoverOriginalPrefab
                                {
                                    instance = instanceRoot,
                                    originalPrefabPath = leftoverPrefabPath
                                });
                                logEntries.Add("Unpacked original instance to give it its own leftover prefab: " + leftoverPrefabPath);
                            }
                            else
                            {
                                logEntries.Add("Unpacked original instance because its source was moved: " + leftoverPrefabPath);
                            }
                        }
                    }

                    Component[] components = remapRoot.GetComponentsInChildren<Component>(true);
                    foreach (Component comp in components)
                    {
                        if (comp != null) RemapSerializedReferences(comp, copiedAssetsMap, selectedMovedPrefabPaths);
                    }

                    EditorUtility.SetDirty(remapRoot);
                    if (remapRoot.scene.IsValid()) EditorSceneManager.MarkSceneDirty(remapRoot.scene);
                    logEntries.Add("Retargeted original object to organized assets: " + remapRoot.name);
                    continue;
                }

                string assetPath = AssetDatabase.GetAssetPath(obj);
                if (IsModelFile(assetPath))
                {
                    logEntries.Add("Left original model unchanged: " + assetPath);
                    continue;
                }

                if (!string.IsNullOrEmpty(assetPath) && assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    RemapGameObjectAssetTree(assetPath, copiedAssetsMap);
                    EditorUtility.SetDirty(obj);
                    logEntries.Add("Retargeted original prefab component references: " + assetPath);
                    continue;
                }

                if (!string.IsNullOrEmpty(assetPath))
                {
                    UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                    if (assets != null)
                    {
                        foreach (UnityEngine.Object asset in assets)
                        {
                            if (asset != null) RemapSerializedReferences(asset, copiedAssetsMap);
                        }
                    }
                    EditorUtility.SetDirty(obj);
                }
                else
                {
                    RemapSerializedReferences(obj, copiedAssetsMap);
                }

                if (!string.IsNullOrEmpty(assetPath)
                    && originalsToDelete != null
                    && originalsToDelete.Contains(assetPath)
                    && copiedAssetsMap.TryGetValue(assetPath, out string newPath))
                {
                    UnityEngine.Object replacement = FindRemappedObject(obj, newPath);
                    if (replacement != null)
                    {
                        selected[i] = replacement;
                        logEntries.Add("Pointed organizer selection at organized copy: " + newPath);
                    }
                }
            }
        }

        private struct LeftoverOriginalPrefab
        {
            public GameObject instance;
            public string originalPrefabPath;
        }

        private static HashSet<string> CollectSelectedPrefabAssetPaths(List<UnityEngine.Object> selected)
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected == null) return paths;
            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                string prefabPath = go != null ? ResolveGameObjectAssetPath(go) : AssetDatabase.GetAssetPath(obj);
                prefabPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(prefabPath);
                if (!string.IsNullOrEmpty(prefabPath)
                    && prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                {
                    paths.Add(prefabPath);
                }
            }
            return paths;
        }

        private static HashSet<string> CollectSelectedMovedPrefabPaths(List<UnityEngine.Object> selected, HashSet<string> originalsToDelete)
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (selected == null || originalsToDelete == null) return paths;
            foreach (UnityEngine.Object obj in selected)
            {
                if (obj == null) continue;
                GameObject go = obj as GameObject;
                if (go == null && obj is Component asComponent) go = asComponent.gameObject;
                if (go == null) continue;
                string prefabPath = null;
                try { prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go); } catch (Exception) { }
                if (string.IsNullOrEmpty(prefabPath)) prefabPath = ResolveGameObjectAssetPath(go);
                prefabPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(prefabPath);
                if (!string.IsNullOrEmpty(prefabPath)
                    && prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                    && originalsToDelete.Contains(prefabPath))
                {
                    paths.Add(prefabPath);
                }
            }
            return paths;
        }

        private static void SaveLeftoverOriginalPrefabs(List<LeftoverOriginalPrefab> leftoverOriginalPrefabs, string outputDirectory, List<string> logEntries)
        {
            if (leftoverOriginalPrefabs == null || leftoverOriginalPrefabs.Count == 0) return;

            foreach (LeftoverOriginalPrefab leftover in leftoverOriginalPrefabs)
            {
                if (leftover.instance == null || string.IsNullOrEmpty(leftover.originalPrefabPath)) continue;

                string destPath = leftover.originalPrefabPath;
                if (KaleidoAssetOrganizerHelpers.IsSameOrInside(destPath, outputDirectory))
                {
                    if (logEntries != null) logEntries.Add("Skipped leftover original prefab inside output: " + destPath);
                    continue;
                }
                if (AssetDatabase.LoadMainAssetAtPath(destPath) != null)
                {
                    string directory = Path.GetDirectoryName(destPath);
                    if (string.IsNullOrEmpty(directory)) directory = "Assets";
                    directory = directory.Replace("\\", "/");
                    string fileName = Path.GetFileNameWithoutExtension(destPath) + " (Original).prefab";
                    destPath = AssetDatabase.GenerateUniqueAssetPath(directory + "/" + fileName);
                }

                string destFolder = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destFolder) && !EnsureSingleAssetDirectory(destFolder.Replace("\\", "/")))
                {
                    if (logEntries != null) logEntries.Add("Could not create leftover original prefab folder: " + destFolder);
                    continue;
                }

                if (PrefabUtility.IsPartOfPrefabInstance(leftover.instance))
                {
                    PrefabUtility.UnpackPrefabInstance(leftover.instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAssetAndConnect(leftover.instance, destPath, InteractionMode.AutomatedAction);
                if (saved == null)
                {
                    if (logEntries != null) logEntries.Add("Could not save leftover original prefab: " + destPath);
                    continue;
                }

                EditorUtility.SetDirty(leftover.instance);
                if (leftover.instance.scene.IsValid()) EditorSceneManager.MarkSceneDirty(leftover.instance.scene);
                if (logEntries != null) logEntries.Add("Saved leftover original prefab: " + destPath);
            }
        }

        private static bool RemapGameObjectAssetTree(string assetPath, Dictionary<string, string> copiedAssetsMap)
        {
            if (string.IsNullOrEmpty(assetPath) || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return false;
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (root == null) return false;
            RemapGameObjectTree(root, copiedAssetsMap);
            EditorUtility.SetDirty(root);
            return true;
        }

        private static void RemapGameObjectTree(
            GameObject root,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<int> skipPrefabOnIds = null,
            HashSet<string> skipPrefabPaths = null)
        {
            if (root == null || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return;
            HashSet<string> skip = ShouldSkipPrefabRemap(root, skipPrefabOnIds) ? skipPrefabPaths : null;
            RemapSerializedReferences(root, copiedAssetsMap, skip);
            Component[] components = root.GetComponentsInChildren<Component>(true);
            if (components != null)
            {
                foreach (Component comp in components)
                {
                    if (comp == null) continue;
                    skip = ShouldSkipPrefabRemap(comp, skipPrefabOnIds) ? skipPrefabPaths : null;
                    RemapSerializedReferences(comp, copiedAssetsMap, skip);
                }
            }
            RemapRendererMaterials(root, copiedAssetsMap, null);
        }

        private static bool ShouldSkipPrefabRemap(UnityEngine.Object obj, HashSet<int> skipPrefabOnIds)
        {
            return obj != null && skipPrefabOnIds != null && skipPrefabOnIds.Contains(obj.GetInstanceID());
        }

        private static UnityEngine.Object RemapReferencedObject(UnityEngine.Object original, Dictionary<string, string> copiedAssetsMap)
        {
            if (original == null || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return original;
            string path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(original));
            if (string.IsNullOrEmpty(path)) return original;
            if (!copiedAssetsMap.TryGetValue(path, out string remappedPath)) return original;
            if (path.Equals(remappedPath, StringComparison.OrdinalIgnoreCase)) return original;
            UnityEngine.Object remapped = FindRemappedObject(original, remappedPath);
            return remapped != null ? remapped : original;
        }

        private static bool IsPoiyomiMaterial(Material material)
        {
            if (material == null) return false;
            if (IsPoiyomiLocked(material)) return true;
            if (HasThryOptimizerProperty(material)) return true;

            string shaderName = material.shader != null ? material.shader.name : string.Empty;
            return !string.IsNullOrEmpty(shaderName)
                && shaderName.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsPoiyomiLocked(Material material)
        {
            if (material == null) return false;
            if (GetThryOptimizerLockValue(material) > 0.5f) return true;
            if (TryThryMaterialIsLocked(material, out bool thryLocked) && thryLocked) return true;

            string shaderName = material.shader != null ? material.shader.name : string.Empty;
            return !string.IsNullOrEmpty(shaderName)
                && shaderName.IndexOf("Locked", StringComparison.OrdinalIgnoreCase) >= 0
                && (shaderName.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) >= 0
                    || shaderName.IndexOf("Hidden", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool HasThryOptimizerProperty(Material material)
        {
            return !string.IsNullOrEmpty(FindThryOptimizerPropertyName(material));
        }

        private static float GetThryOptimizerLockValue(Material material)
        {
            string propertyName = FindThryOptimizerPropertyName(material);
            if (string.IsNullOrEmpty(propertyName)) return 0f;
            try
            {
                return material.GetFloat(propertyName);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        private static string FindThryOptimizerPropertyName(Material material)
        {
            if (material == null) return null;
            if (material.HasProperty("_ShaderOptimizerEnabled")) return "_ShaderOptimizerEnabled";

            Shader shader = material.shader;
            if (shader == null) return null;

            string fromThry = TryThryGetOptimizerPropertyName(shader);
            if (!string.IsNullOrEmpty(fromThry) && material.HasProperty(fromThry)) return fromThry;

            try
            {
                int count = shader.GetPropertyCount();
                for (int i = 0; i < count; i++)
                {
                    ShaderPropertyType propertyType = shader.GetPropertyType(i);
                    if (propertyType != ShaderPropertyType.Float && propertyType != ShaderPropertyType.Range)
                        continue;
                    string propertyName = shader.GetPropertyName(i);
                    if (!string.IsNullOrEmpty(propertyName)
                        && propertyName.IndexOf("ShaderOptimizer", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return propertyName;
                    }
                }
            }
            catch (Exception)
            {
            }
            return fromThry;
        }

        private static string TryThryGetOptimizerPropertyName(Shader shader)
        {
            if (shader == null) return null;
            Type optimizerType = FindThryShaderOptimizerType();
            if (optimizerType == null) return null;
            MethodInfo method = optimizerType.GetMethod("GetOptimizerPropertyName", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Shader) }, null);
            if (method == null) return null;
            try
            {
                return method.Invoke(null, new object[] { shader }) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool TryThryMaterialIsLocked(Material material, out bool isLocked)
        {
            isLocked = false;
            if (material == null) return false;

            Type optimizerType = FindThryShaderOptimizerType();
            if (optimizerType == null) return false;

            MethodInfo materialLocked = optimizerType.GetMethod("IsMaterialLocked", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Material) }, null);
            MethodInfo shaderLocked = optimizerType.GetMethod("IsShaderLocked", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Shader) }, null);
            MethodInfo isLockedMethod = optimizerType.GetMethod("IsLocked", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Material) }, null)
                ?? optimizerType.GetMethod("IsLocked", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Shader) }, null);

            try
            {
                object result = null;
                if (materialLocked != null)
                {
                    result = materialLocked.Invoke(null, new object[] { material });
                }
                else if (shaderLocked != null && material.shader != null)
                {
                    result = shaderLocked.Invoke(null, new object[] { material.shader });
                }
                else if (isLockedMethod != null)
                {
                    result = isLockedMethod.GetParameters()[0].ParameterType == typeof(Material)
                        ? isLockedMethod.Invoke(null, new object[] { material })
                        : isLockedMethod.Invoke(null, new object[] { material.shader });
                }
                if (result is bool locked)
                {
                    isLocked = locked;
                    return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static void UnlockPoiyomiMaterialsAtPaths(IEnumerable<string> paths, HashSet<string> unlockedToRelock, List<string> logEntries)
        {
            if (paths == null) return;

            List<Material> lockedMaterials = new List<Material>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path) || !seen.Add(path)) continue;
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (IsPoiyomiLocked(material)) lockedMaterials.Add(material);
            }

            if (lockedMaterials.Count == 0) return;

            LogThryOptimizer(logEntries);
            EditorUtility.DisplayProgressBar("KaleidoVR Asset Organizer", "Unlocking Poiyomi materials...", 0.55f);
            if (TryUnlockPoiyomiMaterials(lockedMaterials))
            {
                List<Material> stillLocked = new List<Material>();
                foreach (Material material in lockedMaterials)
                {
                    if (IsPoiyomiLocked(material)) stillLocked.Add(material);
                }
                foreach (Material material in stillLocked)
                {
                    TryUnlockPoiyomiMaterials(new List<Material> { material });
                }

                int unlocked = 0;
                foreach (Material material in lockedMaterials)
                {
                    if (material == null || IsPoiyomiLocked(material)) continue;
                    EditorUtility.SetDirty(material);
                    string unlockedPath = AssetDatabase.GetAssetPath(material);
                    if (!string.IsNullOrEmpty(unlockedPath) && unlockedToRelock != null)
                    {
                        unlockedToRelock.Add(unlockedPath);
                    }
                    unlocked++;
                }
                AssetDatabase.SaveAssets();
                if (logEntries != null)
                {
                    logEntries.Add("Unlocked Poiyomi materials for remapping; they will be re-locked after organize: " + unlocked);
                    int leftoverLocked = lockedMaterials.Count - unlocked;
                    if (leftoverLocked > 0)
                    {
                        logEntries.Add("Could not unlock " + leftoverLocked + " Poiyomi material(s) before remapping. Those copies stay locked.");
                    }
                }
                return;
            }

            if (logEntries != null)
            {
                logEntries.Add("Could not unlock " + lockedMaterials.Count + " Poiyomi material(s). Thry ShaderOptimizer was not found, so locked materials were left as-is and their texture slots were not remapped.");
            }
            Debug.LogWarning("[KaleidoVR] Poiyomi materials are locked, but Thry ShaderOptimizer is not in this project. Install Poiyomi/Thry to unlock them during organize. Locked materials were not remapped.");
        }

        private static bool TryUnlockPoiyomiMaterials(List<Material> materials)
        {
            if (materials == null || materials.Count == 0) return true;

            Type optimizerType = FindThryShaderOptimizerType();
            if (optimizerType == null) return false;

            try
            {
                MethodInfo unlockMaterials = FindUnlockMethod(optimizerType, "UnlockMaterials");
                if (unlockMaterials != null)
                {
                    return InvokeThryUnlock(unlockMaterials, materials);
                }

                MethodInfo setLocked = FindUnlockMethod(optimizerType, "SetLockedForAllMaterials");
                if (setLocked != null)
                {
                    return InvokeThrySetLocked(setLocked, materials, 0);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[KaleidoVR] Poiyomi unlock failed: " + ex.Message);
                return false;
            }

            return false;
        }

        private static bool TryLockPoiyomiMaterials(List<Material> materials)
        {
            if (materials == null || materials.Count == 0) return true;

            Type optimizerType = FindThryShaderOptimizerType();
            if (optimizerType == null) return false;

            try
            {
                MethodInfo lockMaterials = FindUnlockMethod(optimizerType, "LockMaterials");
                if (lockMaterials != null)
                {
                    return InvokeThryUnlock(lockMaterials, materials);
                }

                MethodInfo setLocked = FindUnlockMethod(optimizerType, "SetLockedForAllMaterials");
                if (setLocked != null)
                {
                    return InvokeThrySetLocked(setLocked, materials, 1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[KaleidoVR] Poiyomi re-lock failed: " + ex.Message);
                return false;
            }

            return false;
        }

        private static Type s_thryOptimizerType;
        private static bool s_thryOptimizerSearched;
        private static bool s_thryOptimizerLogged;

        private static void LogThryOptimizer(List<string> logEntries)
        {
            if (s_thryOptimizerLogged) return;
            s_thryOptimizerLogged = true;
            Type optimizerType = FindThryShaderOptimizerType();
            if (optimizerType == null)
            {
                if (logEntries != null) logEntries.Add("Thry ShaderOptimizer was not found. Locked Poiyomi materials stay locked.");
                return;
            }
            if (logEntries != null)
            {
                logEntries.Add("Using Thry ShaderOptimizer: " + optimizerType.FullName + " (" + optimizerType.Assembly.GetName().Name + ")");
            }
        }

        private static Type FindThryShaderOptimizerType()
        {
            if (s_thryOptimizerSearched) return s_thryOptimizerType;
            s_thryOptimizerSearched = true;

            string[] typeNames =
            {
                "Thry.ThryEditor.ShaderOptimizer",
                "Thry.ShaderOptimizer",
                "ThryEditor.ShaderOptimizer"
            };
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (string typeName in typeNames)
            {
                Type found = Type.GetType(typeName);
                if (found != null)
                {
                    s_thryOptimizerType = found;
                    return found;
                }
                foreach (Assembly assembly in assemblies)
                {
                    try
                    {
                        found = assembly.GetType(typeName);
                    }
                    catch (Exception)
                    {
                        found = null;
                    }
                    if (found != null)
                    {
                        s_thryOptimizerType = found;
                        return found;
                    }
                }
            }

            foreach (Assembly assembly in assemblies)
            {
                string assemblyName;
                try
                {
                    assemblyName = assembly.GetName().Name;
                }
                catch (Exception)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(assemblyName)
                    || (assemblyName.IndexOf("Thry", StringComparison.OrdinalIgnoreCase) < 0
                        && assemblyName.IndexOf("Poiyomi", StringComparison.OrdinalIgnoreCase) < 0))
                {
                    continue;
                }

                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch (Exception)
                {
                    continue;
                }
                if (types == null) continue;

                foreach (Type type in types)
                {
                    if (type == null || type.Name != "ShaderOptimizer" || !type.IsClass) continue;
                    s_thryOptimizerType = type;
                    return type;
                }
            }

            return null;
        }

        private static MethodInfo FindUnlockMethod(Type optimizerType, string methodName)
        {
            if (optimizerType == null) return null;

            MethodInfo[] methods = optimizerType.GetMethods(BindingFlags.Public | BindingFlags.Static);
            MethodInfo fallback = null;
            foreach (MethodInfo method in methods)
            {
                if (method.Name != methodName) continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 0) continue;
                if (!typeof(System.Collections.IEnumerable).IsAssignableFrom(parameters[0].ParameterType)
                    || parameters[0].ParameterType == typeof(string))
                {
                    continue;
                }
                if (parameters.Length >= 2 && parameters[1].ParameterType.IsEnum) return method;
                if (fallback == null) fallback = method;
            }
            return fallback;
        }

        private static bool InvokeThryUnlock(MethodInfo method, List<Material> materials)
        {
            return InvokeThryMaterialMethod(method, materials, 0);
        }

        private static bool InvokeThrySetLocked(MethodInfo method, List<Material> materials, int lockState)
        {
            return InvokeThryMaterialMethod(method, materials, lockState);
        }

        private static bool InvokeThryMaterialMethod(MethodInfo method, List<Material> materials, int lockState)
        {
            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length == 0) return false;

            object[] args = new object[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                Type paramType = parameters[i].ParameterType;
                if (typeof(System.Collections.IEnumerable).IsAssignableFrom(paramType) && paramType != typeof(string))
                {
                    args[i] = materials;
                }
                else if (paramType == typeof(int))
                {
                    args[i] = lockState;
                }
                else if (paramType == typeof(bool))
                {
                    args[i] = false;
                }
                else if (paramType.IsEnum)
                {
                    args[i] = GetThryProgressBar(paramType);
                }
                else
                {
                    args[i] = paramType.IsValueType ? Activator.CreateInstance(paramType) : null;
                }
            }

            object result = method.Invoke(null, args);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return !(result is bool success) || success;
        }

        private static object GetThryProgressBar(Type enumType)
        {
            try
            {
                return Enum.Parse(enumType, "Uncancellable");
            }
            catch (Exception)
            {
            }
            try
            {
                return Enum.ToObject(enumType, 2);
            }
            catch (Exception)
            {
                return Enum.ToObject(enumType, 0);
            }
        }

        private static void RemapCopiedAssetReferences(Dictionary<string, string> copiedAssetsMap, HashSet<string> protectedAssetPaths)
        {
            if (copiedAssetsMap == null || copiedAssetsMap.Count == 0) return;

            HashSet<string> newPaths = new HashSet<string>(copiedAssetsMap.Values, StringComparer.OrdinalIgnoreCase);
            foreach (string newPath in newPaths)
            {
                if (IsProtectedAssetPath(newPath, protectedAssetPaths)) continue;
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(newPath);
                if (assets == null) continue;
                foreach (UnityEngine.Object asset in assets)
                {
                    if (asset == null) continue;
                    if (asset is Material lockedMat && IsPoiyomiLocked(lockedMat)) continue;
                    RemapSerializedReferences(asset, copiedAssetsMap);
                }
            }
        }

        private static void RemapCopiedMaterialTextures(Dictionary<string, string> copiedAssetsMap, List<string> logEntries)
        {
            if (copiedAssetsMap == null || copiedAssetsMap.Count == 0) return;

            int changed = 0;
            string missed = null;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string destPath in copiedAssetsMap.Values)
            {
                if (string.IsNullOrEmpty(destPath) || !seen.Add(destPath)) continue;
                if (!destPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;

                Material material = AssetDatabase.LoadAssetAtPath<Material>(destPath);
                if (material == null) continue;

                string[] propertyNames;
                try
                {
                    propertyNames = material.GetTexturePropertyNames();
                }
                catch (Exception)
                {
                    continue;
                }
                if (propertyNames == null) continue;

                bool dirty = false;
                for (int i = 0; i < propertyNames.Length; i++)
                {
                    string propertyName = propertyNames[i];
                    if (string.IsNullOrEmpty(propertyName)) continue;

                    Texture texture;
                    try
                    {
                        texture = material.GetTexture(propertyName);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (texture == null) continue;

                    Texture remapped = RemapReferencedObject(texture, copiedAssetsMap) as Texture;
                    if (remapped == null || remapped == texture) continue;

                    try
                    {
                        material.SetTexture(propertyName, remapped);
                        dirty = true;
                        changed++;
                    }
                    catch (Exception)
                    {
                    }

                    Texture current;
                    try
                    {
                        current = material.GetTexture(propertyName);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    if (current == null || missed != null) continue;
                    string currentPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(current));
                    if (string.IsNullOrEmpty(currentPath)) continue;
                    if (!copiedAssetsMap.TryGetValue(currentPath, out string mapped)) continue;
                    if (currentPath.Equals(mapped, StringComparison.OrdinalIgnoreCase)) continue;
                    missed = currentPath;
                }

                if (!dirty) continue;
                EditorUtility.SetDirty(material);
            }

            if (changed > 0 && logEntries != null)
            {
                logEntries.Add("Retargeted material textures: " + changed);
            }
            if (!string.IsNullOrEmpty(missed))
            {
                string message = "Material texture still on a previous file: " + missed;
                if (logEntries != null) logEntries.Add(message);
                Debug.LogWarning("[KaleidoVR] " + message);
            }
        }

        private static bool RemapSerializedReferences(
            UnityEngine.Object target,
            Dictionary<string, string> movedAssetsMap,
            HashSet<string> skipSourcePaths = null)
        {
            if (target == null || movedAssetsMap == null || movedAssetsMap.Count == 0) return false;

            try
            {
                SerializedObject serializedObject = new SerializedObject(target);
                SerializedProperty property = serializedObject.GetIterator();
                List<string> propertyPaths = new List<string>();
                bool enterChildren = true;
                while (property.Next(enterChildren))
                {
                    enterChildren = true;
                    try
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        if (property.name == "m_Script") continue;

                        UnityEngine.Object referenced = property.objectReferenceValue;
                        if (referenced == null) continue;
                        if (IsHierarchyReference(referenced)) continue;

                        string referencedPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(referenced));
                        if (!string.IsNullOrEmpty(referencedPath)
                            && skipSourcePaths != null
                            && skipSourcePaths.Contains(referencedPath))
                        {
                            continue;
                        }
                        if (string.IsNullOrEmpty(referencedPath)) continue;
                        if (!movedAssetsMap.TryGetValue(referencedPath, out string remappedPath)) continue;
                        if (referencedPath.Equals(remappedPath, StringComparison.OrdinalIgnoreCase)) continue;
                        if (FindRemappedObject(referenced, remappedPath) == null) continue;
                        propertyPaths.Add(property.propertyPath);
                    }
                    catch (Exception)
                    {
                        enterChildren = false;
                    }
                }

                if (propertyPaths.Count == 0) return false;

                bool modified = false;
                for (int i = 0; i < propertyPaths.Count; i++)
                {
                    SerializedProperty slot = serializedObject.FindProperty(propertyPaths[i]);
                    if (slot == null || slot.propertyType != SerializedPropertyType.ObjectReference) continue;

                    UnityEngine.Object referenced = slot.objectReferenceValue;
                    if (referenced == null) continue;
                    string referencedPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(referenced));
                    if (string.IsNullOrEmpty(referencedPath)) continue;
                    if (!movedAssetsMap.TryGetValue(referencedPath, out string remappedPath)) continue;
                    if (referencedPath.Equals(remappedPath, StringComparison.OrdinalIgnoreCase)) continue;

                    UnityEngine.Object remapped = FindRemappedObject(referenced, remappedPath);
                    if (remapped == null || remapped == referenced) continue;

                    slot.objectReferenceValue = remapped;
                    modified = true;
                }

                if (!modified) return false;
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(target);
                RecordPrefabModifications(target);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static UnityEngine.Object FindRemappedObject(UnityEngine.Object original, string remappedPath)
        {
            if (original == null || string.IsNullOrEmpty(remappedPath)) return null;

            if (original is Material
                && remappedPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)
                && AssetDatabase.IsMainAsset(original))
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(remappedPath);
                if (material != null) return material;
            }

            Type type = original.GetType();
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(remappedPath);
            if (assets == null || assets.Length == 0)
            {
                return AssetDatabase.LoadAssetAtPath(remappedPath, type)
                    ?? AssetDatabase.LoadMainAssetAtPath(remappedPath);
            }

            long originalLocalId;
            bool hasLocalId = AssetDatabase.TryGetGUIDAndLocalFileIdentifier(original, out _, out originalLocalId);

            UnityEngine.Object idMatch = null;
            UnityEngine.Object nameMatch = null;
            UnityEngine.Object nameMatchIgnoreCase = null;
            UnityEngine.Object onlyTypeMatch = null;
            int typeCount = 0;

            foreach (UnityEngine.Object candidate in assets)
            {
                if (candidate == null || !type.IsInstanceOfType(candidate)) continue;

                typeCount++;
                onlyTypeMatch = candidate;

                if (hasLocalId
                    && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out _, out long candidateId)
                    && candidateId == originalLocalId)
                {
                    idMatch = candidate;
                }

                if (candidate.name == original.name)
                {
                    if (nameMatch == null) nameMatch = candidate;
                }
                else if (nameMatchIgnoreCase == null
                         && string.Equals(candidate.name, original.name, StringComparison.OrdinalIgnoreCase))
                {
                    nameMatchIgnoreCase = candidate;
                }
            }

            if (idMatch != null) return idMatch;
            if (nameMatch != null) return nameMatch;
            if (nameMatchIgnoreCase != null) return nameMatchIgnoreCase;
            if (AssetDatabase.IsMainAsset(original)) return AssetDatabase.LoadMainAssetAtPath(remappedPath);
            if (typeCount == 1) return onlyTypeMatch;
            return null;
        }

        private static bool RemapOrganizedObject(
            GameObject root,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<int> protectedInstanceIds,
            out int materialSlots)
        {
            materialSlots = 0;
            if (root == null || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return false;

            bool changed = false;
            if (!IsProtectedObject(root, protectedInstanceIds)
                && RemapSerializedReferences(root, copiedAssetsMap))
            {
                changed = true;
            }

            Component[] components = root.GetComponentsInChildren<Component>(true);
            if (components != null)
            {
                foreach (Component comp in components)
                {
                    if (comp == null || IsProtectedObject(comp, protectedInstanceIds)) continue;
                    if (RemapSerializedReferences(comp, copiedAssetsMap)) changed = true;
                }
            }

            materialSlots = RemapRendererMaterials(root, copiedAssetsMap, protectedInstanceIds);
            if (materialSlots > 0) changed = true;
            return changed;
        }

        private static int RemapRendererMaterials(
            GameObject root,
            Dictionary<string, string> copiedAssetsMap,
            HashSet<int> protectedInstanceIds)
        {
            if (root == null || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return 0;

            int changedSlots = 0;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null) return 0;

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || IsProtectedObject(renderer, protectedInstanceIds)) continue;

                Material[] materials;
                try
                {
                    materials = renderer.sharedMaterials;
                }
                catch (Exception)
                {
                    continue;
                }
                if (materials == null || materials.Length == 0) continue;

                int slotChanges = 0;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    Material remapped = RemapReferencedObject(materials[i], copiedAssetsMap) as Material;
                    if (remapped == null || remapped == materials[i]) continue;
                    materials[i] = remapped;
                    slotChanges++;
                }
                if (slotChanges == 0) continue;

                bool applied = false;
                try
                {
                    renderer.sharedMaterials = materials;
                    applied = true;
                }
                catch (Exception)
                {
                }

                if (WriteRendererMaterialProperty(renderer, materials)) applied = true;
                if (!applied) continue;

                changedSlots += slotChanges;
                EditorUtility.SetDirty(renderer);
                if (renderer.gameObject != null) EditorUtility.SetDirty(renderer.gameObject);
                RecordPrefabModifications(renderer);
            }

            return changedSlots;
        }

        private static bool WriteRendererMaterialProperty(Renderer renderer, Material[] materials)
        {
            if (renderer == null || materials == null) return false;

            try
            {
                SerializedObject serializedObject = new SerializedObject(renderer);
                SerializedProperty property = serializedObject.FindProperty("m_Materials");
                if (property == null || !property.isArray) return false;
                if (property.arraySize != materials.Length) property.arraySize = materials.Length;
                for (int i = 0; i < materials.Length; i++)
                {
                    property.GetArrayElementAtIndex(i).objectReferenceValue = materials[i];
                }
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void RecordPrefabModifications(UnityEngine.Object target)
        {
            if (target == null) return;
            try
            {
                if (PrefabUtility.IsPartOfPrefabInstance(target))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            }
            catch (Exception)
            {
            }
        }

        private static void RetargetOrganizedOutputMaterials(
            string prefabPath,
            string scenePath,
            Dictionary<string, string> copiedAssetsMap,
            List<string> logEntries)
        {
            if (copiedAssetsMap == null || copiedAssetsMap.Count == 0) return;

            if (!string.IsNullOrEmpty(prefabPath))
            {
                RetargetPrefabAssetMaterials(prefabPath, copiedAssetsMap, logEntries, string.IsNullOrEmpty(scenePath));
            }

            if (!string.IsNullOrEmpty(scenePath))
            {
                RetargetSceneRendererMaterials(scenePath, copiedAssetsMap, logEntries);
            }
        }

        private static void RetargetPrefabAssetMaterials(
            string prefabPath,
            Dictionary<string, string> copiedAssetsMap,
            List<string> logEntries,
            bool reportMisses)
        {
            prefabPath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(prefabPath);
            if (string.IsNullOrEmpty(prefabPath) || AssetDatabase.LoadMainAssetAtPath(prefabPath) == null) return;

            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(prefabPath);
                if (contents == null) return;

                try
                {
                    UnpackAllPrefabInstances(contents, null);
                }
                catch (Exception)
                {
                }

                int materialSlots;
                bool changed = RemapOrganizedObject(contents, copiedAssetsMap, null, out materialSlots);
                if (changed)
                {
                    EditorUtility.SetDirty(contents);
                    GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                    if (saved == null)
                    {
                        if (logEntries != null) logEntries.Add("Could not save packed prefab materials: " + prefabPath);
                    }
                    else if (logEntries != null && materialSlots > 0)
                    {
                        logEntries.Add("Retargeted packed prefab materials: " + materialSlots);
                    }
                }

                if (reportMisses) WarnIfRendererMaterialsStayOnSources(contents, copiedAssetsMap, logEntries);
            }
            catch (Exception ex)
            {
                if (logEntries != null) logEntries.Add("Packed prefab material retarget failed: " + prefabPath + " (" + ex.Message + ")");
                Debug.LogWarning("[KaleidoVR] Packed prefab material retarget failed: " + prefabPath + " (" + ex.Message + ")");
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }

            AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceUpdate);
        }

        private static void RetargetSceneRendererMaterials(
            string scenePath,
            Dictionary<string, string> copiedAssetsMap,
            List<string> logEntries)
        {
            scenePath = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(scenePath);
            if (string.IsNullOrEmpty(scenePath)) return;

            bool openedHere = false;
            Scene scene = default;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (!loaded.IsValid() || !loaded.isLoaded) continue;
                if (!string.Equals(loaded.path, scenePath, StringComparison.OrdinalIgnoreCase)) continue;
                scene = loaded;
                break;
            }

            if (!scene.IsValid() || !scene.isLoaded)
            {
                try
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    openedHere = true;
                }
                catch (Exception ex)
                {
                    if (logEntries != null) logEntries.Add("Could not open organized scene to retarget materials: " + scenePath + " (" + ex.Message + ")");
                    return;
                }
            }

            if (!scene.IsValid() || !scene.isLoaded)
            {
                if (logEntries != null) logEntries.Add("Could not open organized scene to retarget materials: " + scenePath);
                return;
            }

            try
            {
                int materialSlots = 0;
                bool changed = false;
                GameObject[] roots = scene.GetRootGameObjects();
                if (roots != null)
                {
                    foreach (GameObject root in roots)
                    {
                        if (root == null) continue;
                        int slots;
                        if (RemapOrganizedObject(root, copiedAssetsMap, null, out slots)) changed = true;
                        materialSlots += slots;
                        WarnIfRendererMaterialsStayOnSources(root, copiedAssetsMap, logEntries);
                    }
                }

                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    if (materialSlots > 0 && logEntries != null)
                    {
                        logEntries.Add("Retargeted organized scene materials: " + materialSlots);
                    }
                }
            }
            finally
            {
                if (openedHere && scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void WarnIfRendererMaterialsStayOnSources(
            GameObject root,
            Dictionary<string, string> copiedAssetsMap,
            List<string> logEntries)
        {
            string missed = FirstRendererMaterialStillOnSource(root, copiedAssetsMap);
            if (string.IsNullOrEmpty(missed)) return;
            string message = "Hierarchy material still on a previous file: " + missed;
            if (logEntries != null) logEntries.Add(message);
            Debug.LogWarning("[KaleidoVR] " + message);
        }

        private static string FirstRendererMaterialStillOnSource(GameObject root, Dictionary<string, string> copiedAssetsMap)
        {
            if (root == null || copiedAssetsMap == null || copiedAssetsMap.Count == 0) return null;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null) return null;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;

                Material[] materials;
                try
                {
                    materials = renderer.sharedMaterials;
                }
                catch (Exception)
                {
                    continue;
                }
                if (materials == null) continue;

                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    string path = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(AssetDatabase.GetAssetPath(materials[i]));
                    if (string.IsNullOrEmpty(path)) continue;
                    if (!copiedAssetsMap.TryGetValue(path, out string dest)) continue;
                    if (path.Equals(dest, StringComparison.OrdinalIgnoreCase)) continue;
                    return path;
                }
            }

            return null;
        }

        private static bool IsHierarchyReference(UnityEngine.Object referenced)
        {
            if (referenced is Transform) return true;
            if (referenced is Component) return true;
            if (referenced is GameObject && !AssetDatabase.IsMainAsset(referenced)) return true;
            return false;
        }

        private static Type FindTypeByFullName(string fullName)
        {
            Type direct = Type.GetType(fullName + ", VRC.SDK3A") ?? Type.GetType(fullName);
            if (direct != null) return direct;

            Assembly[] assemblies;
            try
            {
                assemblies = AppDomain.CurrentDomain.GetAssemblies();
            }
            catch (Exception)
            {
                return null;
            }

            foreach (var assembly in assemblies)
            {
                if (assembly == null) continue;
                try
                {
                    Type found = assembly.GetType(fullName, false);
                    if (found != null) return found;
                }
                catch (Exception)
                {
                }
            }
            return null;
        }

        private static bool IsFxAnimLayer(SerializedProperty typeProp)
        {
            if (typeProp == null) return false;
            try
            {
                if (typeProp.propertyType == SerializedPropertyType.Enum)
                {
                    string[] names = typeProp.enumNames;
                    int idx = typeProp.enumValueIndex;
                    if (names != null && idx >= 0 && idx < names.Length && names[idx] == "FX")
                    {
                        return true;
                    }
                }
                return typeProp.intValue == 5;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void ApplyVRCDescriptorSetup(GameObject organizedRoot, GameObject originalRoot, Dictionary<string, string> copiedAssetsMap)
        {
            Type vrcDescriptorType = FindTypeByFullName("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
            if (vrcDescriptorType == null)
            {
                Debug.LogWarning("[KaleidoVR] VRCAvatarDescriptor was not found. Install the VRChat Avatars SDK to auto-link FX & Menu.");
                return;
            }

            if (organizedRoot == null) return;

            Component originalDesc = originalRoot != null ? originalRoot.GetComponent(vrcDescriptorType) : null;
            Component descriptor = organizedRoot.GetComponent(vrcDescriptorType);
            if (descriptor == null && originalDesc != null)
            {
                descriptor = organizedRoot.AddComponent(vrcDescriptorType);
            }
            if (descriptor == null) return;

            if (originalDesc != null)
            {
                CopyRemappedDescriptorAssignments(originalDesc, descriptor, copiedAssetsMap);
                return;
            }

            LinkDescriptorFromTransferredAssets(descriptor, copiedAssetsMap);
        }

        private static void CopyRemappedDescriptorAssignments(Component originalDesc, Component descriptor, Dictionary<string, string> copiedAssetsMap)
        {
            try
            {
                SerializedObject src = new SerializedObject(originalDesc);
                SerializedObject dst = new SerializedObject(descriptor);

                CopyRemappedObjectProperty(src, dst, "expressionsMenu", copiedAssetsMap);
                CopyRemappedObjectProperty(src, dst, "expressionParameters", copiedAssetsMap);

                SerializedProperty customize = src.FindProperty("customizeAnimationLayers");
                SerializedProperty customizeDst = dst.FindProperty("customizeAnimationLayers");
                if (customize != null && customizeDst != null) customizeDst.boolValue = customize.boolValue;

                CopyRemappedAnimLayerArray(src, dst, "baseAnimationLayers", copiedAssetsMap);
                CopyRemappedAnimLayerArray(src, dst, "specialAnimationLayers", copiedAssetsMap);
                CopyFaceTrackingFromOriginal(src, dst, originalDesc.gameObject, descriptor.gameObject, copiedAssetsMap);

                dst.ApplyModifiedPropertiesWithoutUndo();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[KaleidoVR] Could not copy VRC Avatar Descriptor assignments: " + ex.Message);
            }
        }

        private static void CopyRemappedObjectProperty(SerializedObject src, SerializedObject dst, string propertyName, Dictionary<string, string> copiedAssetsMap)
        {
            SerializedProperty srcProp = src.FindProperty(propertyName);
            SerializedProperty dstProp = dst.FindProperty(propertyName);
            if (srcProp == null || dstProp == null) return;
            dstProp.objectReferenceValue = RemapReferencedObject(srcProp.objectReferenceValue, copiedAssetsMap);
        }

        private static void CopyRemappedAnimLayerArray(SerializedObject src, SerializedObject dst, string arrayName, Dictionary<string, string> copiedAssetsMap)
        {
            SerializedProperty srcLayers = src.FindProperty(arrayName);
            SerializedProperty dstLayers = dst.FindProperty(arrayName);
            if (srcLayers == null || dstLayers == null || !srcLayers.isArray) return;

            dstLayers.arraySize = srcLayers.arraySize;
            for (int i = 0; i < srcLayers.arraySize; i++)
            {
                SerializedProperty srcLayer = srcLayers.GetArrayElementAtIndex(i);
                SerializedProperty dstLayer = dstLayers.GetArrayElementAtIndex(i);
                CopySerializedBool(srcLayer, dstLayer, "isEnabled");
                CopySerializedBool(srcLayer, dstLayer, "isDefault");
                CopySerializedInt(srcLayer, dstLayer, "type");
                CopyRemappedRelativeObject(srcLayer, dstLayer, "animatorController", copiedAssetsMap);
                CopyRemappedRelativeObject(srcLayer, dstLayer, "mask", copiedAssetsMap);
            }
        }

        private static void CopySerializedBool(SerializedProperty src, SerializedProperty dst, string name)
        {
            SerializedProperty srcProp = src.FindPropertyRelative(name);
            SerializedProperty dstProp = dst.FindPropertyRelative(name);
            if (srcProp != null && dstProp != null) dstProp.boolValue = srcProp.boolValue;
        }

        private static void CopySerializedInt(SerializedProperty src, SerializedProperty dst, string name)
        {
            SerializedProperty srcProp = src.FindPropertyRelative(name);
            SerializedProperty dstProp = dst.FindPropertyRelative(name);
            if (srcProp != null && dstProp != null) dstProp.intValue = srcProp.intValue;
        }

        private static void CopyRemappedRelativeObject(SerializedProperty src, SerializedProperty dst, string name, Dictionary<string, string> copiedAssetsMap)
        {
            SerializedProperty srcProp = src.FindPropertyRelative(name);
            SerializedProperty dstProp = dst.FindPropertyRelative(name);
            if (srcProp == null || dstProp == null) return;
            dstProp.objectReferenceValue = RemapReferencedObject(srcProp.objectReferenceValue, copiedAssetsMap);
        }

        // Checked against VRChat Avatars SDK 3.11.0-beta.3.
        // Face Tracking on VRCAvatarDescriptor was added in 3.10.6. These property names are unchanged through 3.11.0-beta.3.
        // If a later SDK adds or renames fields in that block, update this list.
        private static void CopyFaceTrackingFromOriginal(SerializedObject src, SerializedObject dst, GameObject originalRoot, GameObject organizedRoot, Dictionary<string, string> copiedAssetsMap)
        {
            string[] properties =
            {
                "enableFaceTracking",
                "useAllTrackingKeys",
                "visemeDampenMode",
                "visemeDampenAmount",
                "faceTrackingMeshes",
                "faceTrackingBlendshapesSetList",
                "faceTrackingParameterBehaviors"
            };

            foreach (string propertyName in properties)
            {
                CopyRemappedProperty(src.FindProperty(propertyName), dst.FindProperty(propertyName), originalRoot, organizedRoot, copiedAssetsMap);
            }
        }

        private static void CopyRemappedProperty(SerializedProperty src, SerializedProperty dst, GameObject originalRoot, GameObject organizedRoot, Dictionary<string, string> copiedAssetsMap)
        {
            if (src == null || dst == null) return;

            if (src.isArray && src.propertyType != SerializedPropertyType.String)
            {
                dst.arraySize = src.arraySize;
                for (int i = 0; i < src.arraySize; i++)
                {
                    CopyRemappedProperty(src.GetArrayElementAtIndex(i), dst.GetArrayElementAtIndex(i), originalRoot, organizedRoot, copiedAssetsMap);
                }
                return;
            }

            switch (src.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.Character:
                    dst.intValue = src.intValue;
                    break;
                case SerializedPropertyType.Boolean:
                    dst.boolValue = src.boolValue;
                    break;
                case SerializedPropertyType.Float:
                    dst.floatValue = src.floatValue;
                    break;
                case SerializedPropertyType.String:
                    dst.stringValue = src.stringValue;
                    break;
                case SerializedPropertyType.Color:
                    dst.colorValue = src.colorValue;
                    break;
                case SerializedPropertyType.Vector2:
                    dst.vector2Value = src.vector2Value;
                    break;
                case SerializedPropertyType.Vector3:
                    dst.vector3Value = src.vector3Value;
                    break;
                case SerializedPropertyType.Vector4:
                    dst.vector4Value = src.vector4Value;
                    break;
                case SerializedPropertyType.Quaternion:
                    dst.quaternionValue = src.quaternionValue;
                    break;
                case SerializedPropertyType.Rect:
                    dst.rectValue = src.rectValue;
                    break;
                case SerializedPropertyType.Bounds:
                    dst.boundsValue = src.boundsValue;
                    break;
                case SerializedPropertyType.AnimationCurve:
                    dst.animationCurveValue = src.animationCurveValue;
                    break;
                case SerializedPropertyType.ObjectReference:
                    dst.objectReferenceValue = RetargetDescriptorReference(src.objectReferenceValue, originalRoot, organizedRoot, copiedAssetsMap);
                    break;
                default:
                    CopyRemappedPropertyChildren(src, dst, originalRoot, organizedRoot, copiedAssetsMap);
                    break;
            }
        }

        private static void CopyRemappedPropertyChildren(SerializedProperty src, SerializedProperty dst, GameObject originalRoot, GameObject organizedRoot, Dictionary<string, string> copiedAssetsMap)
        {
            SerializedProperty srcChild = src.Copy();
            SerializedProperty end = src.GetEndProperty();
            if (!srcChild.Next(true)) return;

            do
            {
                if (SerializedProperty.EqualContents(srcChild, end)) break;
                SerializedProperty dstChild = dst.FindPropertyRelative(srcChild.name);
                if (dstChild != null)
                {
                    CopyRemappedProperty(srcChild, dstChild, originalRoot, organizedRoot, copiedAssetsMap);
                }
            }
            while (srcChild.Next(false));
        }

        private static UnityEngine.Object RetargetDescriptorReference(UnityEngine.Object original, GameObject originalRoot, GameObject organizedRoot, Dictionary<string, string> copiedAssetsMap)
        {
            if (original == null) return null;

            UnityEngine.Object onClone = RetargetObjectOntoClone(original, originalRoot, organizedRoot);
            if (onClone != null) return onClone;

            GameObject sourceObject = original as GameObject;
            Component sourceComponent = original as Component;
            if (sourceComponent != null) sourceObject = sourceComponent.gameObject;
            if (sourceObject != null && originalRoot != null && (sourceObject == originalRoot || sourceObject.transform.IsChildOf(originalRoot.transform)))
            {
                return null;
            }

            return RemapReferencedObject(original, copiedAssetsMap);
        }

        private static UnityEngine.Object RetargetObjectOntoClone(UnityEngine.Object original, GameObject originalRoot, GameObject organizedRoot)
        {
            if (original == null || originalRoot == null || organizedRoot == null) return null;

            Component sourceComponent = original as Component;
            GameObject sourceObject = original as GameObject;
            if (sourceComponent != null) sourceObject = sourceComponent.gameObject;
            if (sourceObject == null) return null;

            GameObject located = sourceObject;
            bool locatedIsInstance = located == originalRoot || located.transform.IsChildOf(originalRoot.transform);
            if (!locatedIsInstance)
            {
                located = FindHierarchyMatchForAssetObject(originalRoot, sourceObject, sourceComponent);
                if (located == null) return null;
            }

            string path = TryRelativeHierarchyPath(originalRoot, located);
            if (path == null) return null;
            Transform match = FindChildByPath(organizedRoot.transform, path);
            if (match == null) return null;
            if (sourceComponent == null) return match.gameObject;

            Type componentType = sourceComponent.GetType();
            if (!locatedIsInstance) return match.GetComponent(componentType);

            Component[] sourceComponents = located.GetComponents(componentType);
            int index = 0;
            for (int i = 0; i < sourceComponents.Length; i++)
            {
                if (sourceComponents[i] == sourceComponent)
                {
                    index = i;
                    break;
                }
            }

            Component[] matchComponents = match.GetComponents(componentType);
            if (index < 0 || index >= matchComponents.Length) return null;
            return matchComponents[index];
        }

        private static GameObject FindHierarchyMatchForAssetObject(GameObject root, GameObject assetObject, Component assetComponent)
        {
            if (root == null || assetObject == null) return null;

            if (assetComponent != null)
            {
                Component[] candidates = root.GetComponentsInChildren(assetComponent.GetType(), true);
                if (candidates != null)
                {
                    foreach (Component candidate in candidates)
                    {
                        if (candidate == null) continue;
                        UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(candidate);
                        UnityEngine.Object originalSource = PrefabUtility.GetCorrespondingObjectFromOriginalSource(candidate);
                        if (source == assetComponent || originalSource == assetComponent) return candidate.gameObject;
                    }
                }
            }

            GameObject assetRoot = assetObject.transform.root != null ? assetObject.transform.root.gameObject : assetObject;
            string path = TryRelativeHierarchyPath(assetRoot, assetObject);
            if (path == null) return null;

            Transform found = FindChildByPath(root.transform, path);
            if (found != null) return found.gameObject;

            int slash = path.IndexOf('/');
            if (slash < 0) return null;
            found = FindChildByPath(root.transform, path.Substring(slash + 1));
            return found != null ? found.gameObject : null;
        }

        private static void LinkDescriptorFromTransferredAssets(Component descriptor, Dictionary<string, string> copiedAssetsMap)
        {
            if (descriptor == null || copiedAssetsMap == null) return;

            var expressionsMenuType = FindTypeByFullName("VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu");
            var expressionParamsType = FindTypeByFullName("VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters");

            RuntimeAnimatorController targetFXController = null;
            UnityEngine.Object targetMenu = null;
            UnityEngine.Object targetParams = null;
            foreach (var kvp in copiedAssetsMap)
            {
                UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(kvp.Value);
                if (asset is RuntimeAnimatorController rac && rac.name.ToLowerInvariant().Contains("fx"))
                {
                    targetFXController = rac;
                }
                else if (asset != null && expressionsMenuType != null && expressionsMenuType.IsAssignableFrom(asset.GetType()))
                {
                    targetMenu = asset;
                }
                else if (asset != null && expressionParamsType != null && expressionParamsType.IsAssignableFrom(asset.GetType()))
                {
                    targetParams = asset;
                }
            }

            try
            {
                SerializedObject descriptorObject = new SerializedObject(descriptor);
                SerializedProperty menuProp = descriptorObject.FindProperty("expressionsMenu");
                SerializedProperty paramsProp = descriptorObject.FindProperty("expressionParameters");
                if (menuProp != null && targetMenu != null) menuProp.objectReferenceValue = targetMenu;
                if (paramsProp != null && targetParams != null) paramsProp.objectReferenceValue = targetParams;

                SerializedProperty layers = descriptorObject.FindProperty("baseAnimationLayers");
                if (layers != null && targetFXController != null)
                {
                    for (int i = 0; i < layers.arraySize; i++)
                    {
                        SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                        SerializedProperty typeProp = layer.FindPropertyRelative("type");
                        bool isFx = IsFxAnimLayer(typeProp);

                        if (!isFx && i != 4) continue;
                        if (!isFx && i == 4 && layers.arraySize != 5) continue;

                        SerializedProperty isDefaultProp = layer.FindPropertyRelative("isDefault");
                        SerializedProperty controllerProp = layer.FindPropertyRelative("animatorController");
                        SerializedProperty enabledProp = layer.FindPropertyRelative("isEnabled");
                        if (isDefaultProp != null) isDefaultProp.boolValue = false;
                        if (enabledProp != null) enabledProp.boolValue = true;
                        if (controllerProp != null) controllerProp.objectReferenceValue = targetFXController;
                        if (isFx) break;
                    }
                }

                descriptorObject.ApplyModifiedPropertiesWithoutUndo();
            }
            catch (Exception ex) { Debug.LogWarning("[KaleidoVR] Reflection error: " + ex.Message); }
        }

        private static bool PrepareOutputFolders(string outputDirectory, List<string> logEntries)
        {
            if (!EnsureSingleAssetDirectory(outputDirectory))
            {
                logEntries.Add("Folder create failed: " + outputDirectory);
                return false;
            }
            return true;
        }

        private static void RemoveEmptyOutputFolders(string outputDirectory, List<string> logEntries)
        {
            string root = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(outputDirectory);
            if (string.IsNullOrEmpty(root) || !AssetDatabase.IsValidFolder(root)) return;

            List<string> folders = new List<string>();
            CollectAssetFoldersDepthFirst(root, folders);
            foreach (string folder in folders)
            {
                if (folder.Equals(root, StringComparison.OrdinalIgnoreCase)) continue;
                if (!IsAssetFolderEmpty(folder)) continue;
                if (AssetDatabase.DeleteAsset(folder))
                {
                    if (logEntries != null) logEntries.Add("Removed empty folder: " + folder);
                }
            }
        }

        private static void CollectAssetFoldersDepthFirst(string folder, List<string> list)
        {
            string[] subs = AssetDatabase.GetSubFolders(folder);
            if (subs != null)
            {
                foreach (string sub in subs)
                {
                    CollectAssetFoldersDepthFirst(sub, list);
                }
            }
            list.Add(folder);
        }

        private static bool IsAssetFolderEmpty(string assetPath)
        {
            if (AssetDatabase.GetSubFolders(assetPath).Length > 0) return false;

            string projectRoot = GetProjectRootPath();
            string abs = Path.GetFullPath(Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
            if (!Directory.Exists(abs)) return true;

            foreach (string entry in Directory.GetFileSystemEntries(abs))
            {
                string name = Path.GetFileName(entry);
                if (string.IsNullOrEmpty(name)) continue;
                if (name.Equals(".DS_Store", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                return false;
            }
            return true;
        }

        // Create the exact folder path. Never use CreateFolder — if the name already
        // exists on disk, Unity invents "Models 1", "Models 2", and so on.
        public static bool EnsureSingleAssetDirectory(string targetFolderPath)
        {
            string normalized = KaleidoAssetOrganizerHelpers.NormalizeAssetPath(targetFolderPath);
            if (string.IsNullOrEmpty(normalized)) return false;

            if (!KaleidoAssetOrganizerHelpers.IsInsideAssets(normalized))
            {
                Debug.LogWarning("[KaleidoVR] Output folder must be inside Assets: " + targetFolderPath);
                return false;
            }

            if (normalized.Equals("Assets", StringComparison.OrdinalIgnoreCase)) return true;
            if (AssetDatabase.IsValidFolder(normalized)) return true;

            string projectRoot = GetProjectRootPath();
            string assetsAbsolute = Path.GetFullPath(Path.Combine(projectRoot, "Assets"));
            string folderAbsolute = Path.GetFullPath(Path.Combine(projectRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            string assetsPrefix = assetsAbsolute.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!folderAbsolute.StartsWith(assetsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[KaleidoVR] Refusing to create a folder outside Assets: " + normalized);
                return false;
            }

            if (!Directory.Exists(folderAbsolute))
            {
                Directory.CreateDirectory(folderAbsolute);
            }

            string current = "Assets";
            string[] parts = normalized.Split('/');
            for (int i = 1; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                current += "/" + parts[i];
                if (AssetDatabase.IsValidFolder(current)) continue;

                AssetDatabase.ImportAsset(current, ImportAssetOptions.ForceSynchronousImport);
                if (!AssetDatabase.IsValidFolder(current))
                {
                    AssetDatabase.Refresh();
                }
                if (!AssetDatabase.IsValidFolder(current))
                {
                    Debug.LogWarning("[KaleidoVR] Could not register folder with Unity: " + current);
                    return false;
                }
            }

            return AssetDatabase.IsValidFolder(normalized);
        }
    }
}

namespace KaleidoVR.EditorTools
{
    public static class KaleidoAssetOrganizerUI
    {
        private static readonly string[] organizeActions = new string[] { "Copy", "Move", "Ignore" };
        private static GUIStyle dropTitleStyle;
        private static GUIStyle dropHintStyle;
        private static bool cachedDropProSkin = true;
        private static string logoTrimPath;
        private static Rect logoTrimUv = new Rect(0f, 0f, 1f, 1f);

        public static void WarmLogoTrim(Texture2D logo)
        {
            if (logo != null) LogoTexCoords(logo);
        }

        public static void DrawHeader(KaleidoAssetOrganizer window, Texture2D logo)
        {
            GUIStyle centeredTitleStyle = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
            GUILayout.Space(10); GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace();
            if (logo != null) DrawTrimmedLogo(logo, 160f, 100f);
            else { GUILayout.Label($"...Place your logo at {KaleidoAssetOrganizer.ICON_PATH}...", EditorStyles.miniLabel); }
            GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.Space(10);
            GUILayout.Label(KaleidoAssetOrganizer.ReleaseName, centeredTitleStyle);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("KaleidoVR (Credits)", GUILayout.Width(160), GUILayout.Height(22)))
                KaleidoVRCreditsWindow.Open();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private static Rect LogoTexCoords(Texture2D logo)
        {
            string path = AssetDatabase.GetAssetPath(logo);
            if (path == logoTrimPath) return logoTrimUv;

            logoTrimPath = path;
            logoTrimUv = new Rect(0f, 0f, 1f, 1f);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return logoTrimUv;

            Texture2D probe = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                if (probe.LoadImage(File.ReadAllBytes(path), false))
                {
                    Color32[] pixels = probe.GetPixels32();
                    int width = probe.width;
                    int height = probe.height;
                    int minX = width, maxX = -1, minY = height, maxY = -1;
                    for (int y = 0; y < height; y++)
                    {
                        int row = y * width;
                        for (int x = 0; x < width; x++)
                        {
                            if (pixels[row + x].a <= 8) continue;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                    if (maxX >= minX && maxY >= minY)
                    {
                        logoTrimUv = new Rect(
                            minX / (float)width,
                            minY / (float)height,
                            (maxX - minX + 1) / (float)width,
                            (maxY - minY + 1) / (float)height);
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
            }

            return logoTrimUv;
        }

        private static void DrawTrimmedLogo(Texture2D logo, float maxWidth, float maxHeight)
        {
            Rect uv = LogoTexCoords(logo);
            float sourceWidth = Mathf.Max(1f, logo.width * uv.width);
            float sourceHeight = Mathf.Max(1f, logo.height * uv.height);
            float scale = Mathf.Min(maxWidth / sourceWidth, maxHeight / sourceHeight);
            float drawWidth = Mathf.Round(sourceWidth * scale);
            float drawHeight = Mathf.Round(sourceHeight * scale);
            Rect logoRect = GUILayoutUtility.GetRect(drawWidth, drawHeight, GUILayout.Width(drawWidth), GUILayout.Height(drawHeight));
            GUI.DrawTextureWithTexCoords(logoRect, logo, uv);
        }

        public static void DrawTabs(KaleidoAssetOrganizer window)
        {
            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Toggle(window.uiTab == 0, "Organize", EditorStyles.miniButton, GUILayout.Height(24), GUILayout.ExpandWidth(true)))
                window.uiTab = 0;
            if (GUILayout.Toggle(window.uiTab == 1, "Settings (Beta)", EditorStyles.miniButton, GUILayout.Height(24), GUILayout.ExpandWidth(true)))
                window.uiTab = 1;
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        public static void DrawOutputDirectory(KaleidoAssetOrganizer window)
        {
            GUILayout.Label("Output Directory", EditorStyles.boldLabel); EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(true); EditorGUILayout.TextField(window.outputDirectory, GUILayout.ExpandWidth(true)); EditorGUI.EndDisabledGroup();
            if (GUILayout.Button("Select Folder", GUILayout.Width(100)))
            {
                string path = EditorUtility.OpenFolderPanel("Select Output Folder", Application.dataPath, "");
                if (!string.IsNullOrEmpty(path))
                {
                    string dataPath = Application.dataPath.Replace("\\", "/");
                    string picked = path.Replace("\\", "/");
                    if (picked.Equals(dataPath, StringComparison.OrdinalIgnoreCase))
                    {
                        EditorUtility.DisplayDialog("KaleidoVR Asset Organizer", "Pick a folder under Assets, not the Assets root.", "OK");
                    }
                    else if (picked.StartsWith(dataPath + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        window.outputDirectory = KaleidoAssetOrganizerHelpers.NormalizeAssetPath("Assets" + picked.Substring(dataPath.Length));
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("KaleidoVR Asset Organizer", "Pick a folder inside this project's Assets folder.", "OK");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        public static bool IsSampleSceneName(string name)
        {
            return string.IsNullOrEmpty(name)
                || name == "OrganizedScene"
                || name == "MyAvatar_Scene"
                || name == "Test"
                || name == "Test_Scene"
                || name == "Test Scene"
                || name == "Name Scene"
                || name == KaleidoAssetOrganizer.SAMPLE_SCENE_NAME;
        }

        public static bool IsSamplePrefabName(string name)
        {
            return string.IsNullOrEmpty(name)
                || name == "NewAvatar"
                || name == "MyAvatar"
                || name == "Test"
                || name == "Test Prefab"
                || name == "Name Prefab"
                || name == KaleidoAssetOrganizer.SAMPLE_PREFAB_NAME;
        }

        public static void ApplyNamesFromObject(KaleidoAssetOrganizer window, string objectName)
        {
            if (window == null) return;
            string baseName = SanitizeDroppedObjectName(objectName);
            if (string.IsNullOrEmpty(baseName)) baseName = "Avatar";
            window.sceneName = baseName;
            window.prefabName = baseName;
        }

        private static string SanitizeDroppedObjectName(string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName)) return string.Empty;
            string name = objectName.Trim();
            if (name.EndsWith(" Prefab", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - " Prefab".Length).TrimEnd();
            if (name.EndsWith(" Scene", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - " Scene".Length).TrimEnd();
            if (name.EndsWith("_Scene", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - "_Scene".Length).TrimEnd();
            if (name.EndsWith("_Prefab", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - "_Prefab".Length).TrimEnd();
            return name;
        }

        public static void DrawSettings(KaleidoAssetOrganizer window)
        {
            GUILayout.Label("Settings & Automation Pipelines", EditorStyles.boldLabel);
            if (window.objectsToOrganize != null
                && window.objectsToOrganize.Count > 0
                && window.objectsToOrganize[0] != null
                && (IsSampleSceneName(window.sceneName) || IsSamplePrefabName(window.prefabName)))
            {
                ApplyNamesFromObject(window, window.objectsToOrganize[0].name);
            }
            window.sceneName = EditorGUILayout.TextField("Scene Name", window.sceneName);
            window.prefabName = EditorGUILayout.TextField("Prefab Name", window.prefabName);

            float originalLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 220f;
            window.renameOldAndNewObjects = EditorGUILayout.Toggle("Rename Old / New Objects", window.renameOldAndNewObjects);
            EditorGUIUtility.labelWidth = originalLabelWidth;
        }

        private static void EnsureDropStyles()
        {
            bool pro = EditorGUIUtility.isProSkin;
            if (dropTitleStyle != null && cachedDropProSkin == pro) return;
            cachedDropProSkin = pro;

            dropTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                wordWrap = true
            };
            dropTitleStyle.normal.textColor = pro ? new Color(0.45f, 0.92f, 1f, 1f) : new Color(0.05f, 0.38f, 0.62f, 1f);

            dropHintStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            dropHintStyle.normal.textColor = pro ? new Color(0.82f, 0.92f, 0.42f, 1f) : new Color(0.28f, 0.45f, 0.02f, 1f);
        }

        private static void DrawBoxOutline(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), color);
        }

        private static void DrawProminentOrganizeDrop(List<UnityEngine.Object> list)
        {
            EnsureDropStyles();
            Rect dropArea = GUILayoutUtility.GetRect(0, 78, GUILayout.ExpandWidth(true));
            bool dragging = DragAndDrop.objectReferences != null && DragAndDrop.objectReferences.Length > 0;
            bool hover = dragging && dropArea.Contains(Event.current.mousePosition);
            bool pro = EditorGUIUtility.isProSkin;
            Color fill = hover
                ? (pro ? new Color(0.12f, 0.32f, 0.18f, 1f) : new Color(0.72f, 0.92f, 0.74f, 1f))
                : (pro ? new Color(0.13f, 0.20f, 0.28f, 1f) : new Color(0.82f, 0.90f, 0.97f, 1f));
            Color border = hover ? new Color(0.20f, 0.72f, 0.32f, 1f) : new Color(0.20f, 0.62f, 0.90f, 1f);

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(dropArea, fill);
                DrawBoxOutline(dropArea, border);
            }

            int ready = 0;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null) ready++;
                }
            }

            Rect titleRect = new Rect(dropArea.x + 10, dropArea.y + 10, dropArea.width - 20, 24);
            Rect hintRect = new Rect(dropArea.x + 12, dropArea.y + 34, dropArea.width - 24, 36);
            GUI.Label(titleRect, "Drop your avatar here", dropTitleStyle);
            string hint = ready == 0
                ? "Prefab, scene instance, or character FBX"
                : (ready == 1 ? "1 avatar ready  ·  drop another, or use the slots below" : ready + " avatars ready  ·  drop another, or use the slots below");
            GUI.Label(hintRect, hint, dropHintStyle);
            KaleidoAssetOrganizerHelpers.HandleDragAndDrop(dropArea, list);
        }

        public static void DrawObjectsToOrganize(KaleidoAssetOrganizer window)
        {
            GUILayout.Label("Objects to Organize", EditorStyles.boldLabel);
            int countBeforeDrop = window.objectsToOrganize.Count;
            DrawProminentOrganizeDrop(window.objectsToOrganize);

            if (window.objectsToOrganize.Count > countBeforeDrop && window.objectsToOrganize.Count > 0 && window.objectsToOrganize[countBeforeDrop] != null)
            {
                if (IsSampleSceneName(window.sceneName) || IsSamplePrefabName(window.prefabName))
                {
                    ApplyNamesFromObject(window, window.objectsToOrganize[countBeforeDrop].name);
                }
            }

            for (int i = 0; i < window.objectsToOrganize.Count; i++)
            {
                Rect rowRect = EditorGUILayout.BeginHorizontal(); if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(rowRect, i % 2 == 0 ? new Color(0.18f, 0.18f, 0.18f, 1f) : new Color(0.23f, 0.23f, 0.23f, 1f));
                GUILayout.Space(5); UnityEngine.Object oldObj = window.objectsToOrganize[i]; window.objectsToOrganize[i] = EditorGUILayout.ObjectField(window.objectsToOrganize[i], typeof(UnityEngine.Object), true, GUILayout.ExpandWidth(true));

                Event evt = Event.current;
                if ((evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform) && rowRect.Contains(evt.mousePosition))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        if (DragAndDrop.objectReferences.Length > 0)
                        {
                            window.objectsToOrganize[i] = DragAndDrop.objectReferences[0];
                            GUI.changed = true;
                        }
                    }
                    evt.Use();
                }
                if (i == 0 && window.objectsToOrganize[i] != oldObj && window.objectsToOrganize[i] != null) ApplyNamesFromObject(window, window.objectsToOrganize[i].name);
                if (GUILayout.Button("X", GUILayout.Width(25)))
                {
                    window.objectsToOrganize.RemoveAt(i); i--;
                    if (window.objectsToOrganize.Count == 0) { window.sceneName = KaleidoAssetOrganizer.SAMPLE_SCENE_NAME; window.prefabName = KaleidoAssetOrganizer.SAMPLE_PREFAB_NAME; }
                    else if (i < 0 && window.objectsToOrganize.Count > 0 && window.objectsToOrganize[0] != null) ApplyNamesFromObject(window, window.objectsToOrganize[0].name);
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.BeginHorizontal(); GUILayout.Space(5); if (GUILayout.Button("+", GUILayout.Width(35))) window.objectsToOrganize.Add(null);
            if (GUILayout.Button("-", GUILayout.Width(35)) && window.objectsToOrganize.Count > 0) { window.objectsToOrganize.RemoveAt(window.objectsToOrganize.Count - 1); if (window.objectsToOrganize.Count == 0) { window.sceneName = KaleidoAssetOrganizer.SAMPLE_SCENE_NAME; window.prefabName = KaleidoAssetOrganizer.SAMPLE_PREFAB_NAME; } }
            GUILayout.FlexibleSpace(); EditorGUILayout.EndHorizontal();
        }

        public static void DrawOrganizeOptions(KaleidoAssetOrganizer window)
        {
            GUILayout.Label("Export List Options", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(14);
            EditorGUILayout.BeginVertical();
            bool drewSpecialWarning = false;
            foreach (var key in new List<string>(window.organizeOptions.Keys))
            {
                if (!drewSpecialWarning && IsSpecialUseExportType(key))
                {
                    DrawSpecialUseWarning();
                    drewSpecialWarning = true;
                }

                EditorGUILayout.BeginHorizontal(); GUIContent rowContent = new GUIContent($" {FriendlyName(key)}", GetNativeUnityIcon(key)); GUILayout.Label(rowContent, GUILayout.Height(18), GUILayout.Width(240)); GUILayout.FlexibleSpace();
                int currentIndex = Array.IndexOf(organizeActions, window.organizeOptions[key]); int selectedIndex = EditorGUILayout.Popup(currentIndex < 0 ? 0 : currentIndex, organizeActions, GUILayout.Width(90)); window.organizeOptions[key] = organizeActions[selectedIndex]; EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
            GUILayout.Space(14);
            EditorGUILayout.EndHorizontal();
        }

        private static Texture GetNativeUnityIcon(string typeName)
        {
            string iconName = typeName switch { "GameObject" => "Prefab Icon", "Texture2D" => "Texture2D Icon", "Cubemap" => "Cubemap Icon", "Material" => "Material Icon", "VRCExpressionParameters" => "ScriptableObject Icon", "VRCExpressionsMenu" => "ScriptableObject Icon", "BlendTree" => "BlendTree Icon", "AnimationClip" => "AnimationClip Icon", "AnimatorOverrideController" => "AnimatorOverrideController Icon", "AnimatorController" => "AnimatorController Icon", "AvatarMask" => "AvatarMask Icon", "AudioClip" => "AudioClip Icon", "Shader" => "Shader Icon", "MonoScript" => "cs Script Icon", _ => "DefaultAsset Icon" };
            try
            {
                GUIContent content = EditorGUIUtility.IconContent(iconName);
                return content != null ? content.image : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool IsSpecialUseExportType(string typeName)
        {
            return typeName == "Shader" || typeName == "MonoScript" || typeName == "DefaultAsset";
        }

        private static void DrawSpecialUseWarning()
        {
            GUILayout.Space(4);
            Color previous = GUI.contentColor;
            GUI.contentColor = EditorGUIUtility.isProSkin
                ? new Color(1f, 0.78f, 0.28f)
                : new Color(0.55f, 0.32f, 0f);
            GUILayout.Label("Warning (Special use case)", EditorStyles.miniBoldLabel);
            GUI.contentColor = previous;
        }

        private static string FolderPreview(string parent, string child)
        {
            parent = (parent ?? string.Empty).Replace("\\", "/").Trim().Trim('/');
            child = (child ?? string.Empty).Replace("\\", "/").Trim().Trim('/');
            if (string.IsNullOrEmpty(parent)) return child;
            if (string.IsNullOrEmpty(child)) return parent;
            return parent + "/" + child;
        }

        private static string DrawParentFolderField(string label, string value)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(label, EditorStyles.boldLabel, GUILayout.Width(118));
            value = EditorGUILayout.TextField(value);
            EditorGUILayout.EndHorizontal();
            return value;
        }

        private static string DrawChildFolderField(string label, string value, string parentPath)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(14);
            GUILayout.Label("└  " + label, GUILayout.Width(104));
            value = EditorGUILayout.TextField(value);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(32);
            EditorGUILayout.LabelField(FolderPreview(parentPath, value), EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            return value;
        }

        private static string FriendlyName(string typeName)
        {
            return typeName switch { "GameObject" => "GameObject (FBX)", "Texture2D" => "Texture2D Maps", "VRCExpressionParameters" => "VRCExpressionParameters", "VRCExpressionsMenu" => "VRCExpressionsMenu", "MonoScript" => "MonoScript (C#)", "DefaultAsset" => "DefaultAsset (DLLs)", _ => typeName };
        }

        public static void DrawIgnoreList(KaleidoAssetOrganizer window)
        {
            GUILayout.Label("Ignore List", EditorStyles.boldLabel); Rect ignoreDropArea = GUILayoutUtility.GetRect(0, 30, GUILayout.ExpandWidth(true)); GUI.Box(ignoreDropArea, "Drag objects to leave out of the organized prefab and scene", EditorStyles.helpBox); KaleidoAssetOrganizerHelpers.HandleDragAndDrop(ignoreDropArea, window.ignoreList);
            for (int i = 0; i < window.ignoreList.Count; i++)
            {
                Rect rowRect = EditorGUILayout.BeginHorizontal(); window.ignoreList[i] = EditorGUILayout.ObjectField(window.ignoreList[i], typeof(UnityEngine.Object), true, GUILayout.ExpandWidth(true));
                Event evt = Event.current;
                if ((evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform) && rowRect.Contains(evt.mousePosition))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        if (DragAndDrop.objectReferences.Length > 0)
                        {
                            window.ignoreList[i] = DragAndDrop.objectReferences[0];
                            GUI.changed = true;
                        }
                    }
                    evt.Use();
                }
                if (GUILayout.Button("X", GUILayout.Width(25))) { window.ignoreList.RemoveAt(i); i--; }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.BeginHorizontal(); GUILayout.Space(5); if (GUILayout.Button("+", GUILayout.Width(35))) window.ignoreList.Add(null); GUILayout.FlexibleSpace(); EditorGUILayout.EndHorizontal();
        }

        public static void DrawOrganizeButton(KaleidoAssetOrganizer window) { if (GUILayout.Button("Organize Assets", GUILayout.Height(35))) KaleidoAssetOrganizerLogic.OrganizeAssets(window); }
        public static void DrawDiscordButton() { GUILayout.Space(2); if (GUILayout.Button("💬 Join the Discord Server", GUILayout.Height(24))) Application.OpenURL("https://discord.com/invite/cRsufJssTA"); }
        public static void DrawClearLogCacheButton()
        {
            GUILayout.Space(2);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Clear Log Cache", EditorStyles.miniButton, GUILayout.Width(120), GUILayout.Height(18)))
            {
                KaleidoAssetOrganizerLogic.ClearOrganizerLogs();
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }
        public static void DrawFooter()
        {
            GUILayout.Space(5);
            GUILayout.Label("Created and maintained by KaleidoVR", EditorStyles.centeredGreyMiniLabel);
            if (GUILayout.Button("Visit kalivr.com", EditorStyles.centeredGreyMiniLabel))
            {
                Application.OpenURL("https://kalivr.com");
            }
            GUILayout.Space(8);
        }

        public static void DrawFolderSettingsBeta(KaleidoAssetOrganizer window)
        {
            if (window.folderLayout == null) window.folderLayout = KaleidoOrganizerFolderLayout.CreateDefault();
            KaleidoOrganizerFolderLayout layout = window.folderLayout;

            EditorGUILayout.HelpBox("Beta. Rename the output folders and choose where each asset type lands. Copy, Move, and Ignore stay on Organize.", MessageType.Info);

            GUILayout.Label("Folder layout", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Parents are the folders under Output. Child rows show the full path they land in.", EditorStyles.miniLabel);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(14);
            EditorGUILayout.BeginVertical();
            layout.models = DrawParentFolderField("Models", layout.models);
            layout.materials = DrawParentFolderField("Materials", layout.materials);
            GUILayout.Space(6);
            layout.textures = DrawParentFolderField("Textures", layout.textures);
            layout.normals = DrawChildFolderField("Normals", layout.normals, layout.textures);
            layout.emissions = DrawChildFolderField("Emissions", layout.emissions, layout.textures);
            layout.metallic = DrawChildFolderField("Metallic", layout.metallic, layout.textures);
            layout.roughness = DrawChildFolderField("Roughness", layout.roughness, layout.textures);
            layout.ao = DrawChildFolderField("AO", layout.ao, layout.textures);
            layout.icons = DrawChildFolderField("Icons", layout.icons, layout.textures);
            layout.textureMasks = DrawChildFolderField("Masks", layout.textureMasks, layout.textures);
            layout.matCaps = DrawChildFolderField("MatCaps", layout.matCaps, layout.textures);
            layout.cubeMaps = DrawChildFolderField("CubeMaps", layout.cubeMaps, layout.textures);
            GUILayout.Space(6);
            layout.audio = DrawParentFolderField("Audio", layout.audio);
            layout.prefabs = DrawParentFolderField("Prefabs", layout.prefabs);
            layout.other = DrawParentFolderField("Other", layout.other);
            GUILayout.Space(6);
            layout.vrcRoot = DrawParentFolderField("VRChat root", layout.vrcRoot);
            layout.animations = DrawChildFolderField("Animations", layout.animations, layout.vrcRoot);
            layout.blendTrees = DrawChildFolderField("Blend Trees", layout.blendTrees, layout.vrcRoot);
            layout.avatarMasks = DrawChildFolderField("Avatar Masks", layout.avatarMasks, layout.vrcRoot);
            layout.controllers = DrawChildFolderField("Controllers", layout.controllers, layout.vrcRoot);
            layout.menus = DrawChildFolderField("Menus", layout.menus, layout.vrcRoot);
            layout.parameters = DrawChildFolderField("Parameters", layout.parameters, layout.vrcRoot);
            EditorGUILayout.EndVertical();
            GUILayout.Space(14);
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("Where each type goes", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Copy / Move / Ignore stay on Organize. This only picks the folder.", EditorStyles.miniLabel);

            string[] slotKeys = KaleidoOrganizerFolderLayout.TypeSlotKeys;
            string[] slotLabels = new string[slotKeys.Length];
            for (int i = 0; i < slotKeys.Length; i++) slotLabels[i] = KaleidoOrganizerFolderLayout.SlotLabel(slotKeys[i]);

            if (layout.typeSlots == null) layout.ResetTypeSlots();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(14);
            EditorGUILayout.BeginVertical();
            bool drewSpecialWarning = false;
            foreach (string typeName in new List<string>(window.organizeOptions.Keys))
            {
                if (!drewSpecialWarning && IsSpecialUseExportType(typeName))
                {
                    DrawSpecialUseWarning();
                    drewSpecialWarning = true;
                }

                if (!layout.typeSlots.ContainsKey(typeName)) layout.typeSlots[typeName] = KaleidoOrganizerFolderLayout.SlotOther;
                int current = Mathf.Max(0, Array.IndexOf(slotKeys, layout.typeSlots[typeName]));
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(new GUIContent(" " + FriendlyName(typeName), GetNativeUnityIcon(typeName)), GUILayout.Height(18), GUILayout.Width(220));
                GUILayout.FlexibleSpace();
                int picked = EditorGUILayout.Popup(current, slotLabels, GUILayout.Width(140));
                layout.typeSlots[typeName] = slotKeys[Mathf.Clamp(picked, 0, slotKeys.Length - 1)];
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
            GUILayout.Space(14);
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("These settings apply to", EditorStyles.boldLabel);
            bool thisOutput = window.folderSettingsForThisOutput;
            if (EditorGUILayout.ToggleLeft("All organizes", !thisOutput) && thisOutput)
            {
                layout.Save(window.outputDirectory, true);
                window.folderSettingsForThisOutput = false;
                layout.Load(window.outputDirectory, false);
                GUI.changed = true;
            }
            if (EditorGUILayout.ToggleLeft("This output folder only", thisOutput) && !thisOutput)
            {
                layout.Save(window.outputDirectory, false);
                window.folderSettingsForThisOutput = true;
                layout.Load(window.outputDirectory, true);
                GUI.changed = true;
            }

            GUILayout.Space(6);
            if (GUILayout.Button("Reset to defaults"))
            {
                layout.ResetToDefaults();
                GUI.changed = true;
            }
        }
    }
}
