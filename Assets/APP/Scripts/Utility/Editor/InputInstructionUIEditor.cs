#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(InputInstructionUI), editorForChildClasses: true)]
[CanEditMultipleObjects]
public class InputInstructionUIEditor : Editor
{
    private static bool showCore = true;
    private static bool showDisplayRules = true;
    private static bool showTheme = false;
    private static bool showReferences = false;
    private static bool showButtonSettings = true;

    private readonly HashSet<string> handledProperties = new HashSet<string>();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        handledProperties.Clear();

        handledProperties.Add("m_Script");
        using (new EditorGUI.DisabledScope(true))
        {
            SerializedProperty scriptProp = serializedObject.FindProperty("m_Script");
            if (scriptProp != null) EditorGUILayout.PropertyField(scriptProp);
        }

        EditorGUILayout.Space(4);

        SerializedProperty showPrefixProp = FindAndMark("showPrefix");
        SerializedProperty isHoldingProp = FindAndMark("isHolding");
        SerializedProperty customTextProp = FindAndMark("customText");
        SerializedProperty iconOnlyProp = FindAndMark("iconOnly");
        SerializedProperty hideUntilAnyInputProp = FindAndMark("hideUntilAnyInput");

        bool showPrefix = showPrefixProp != null && showPrefixProp.boolValue;
        bool isHolding = isHoldingProp != null && isHoldingProp.boolValue;
        bool customText = customTextProp != null && customTextProp.boolValue;
        bool iconOnly = iconOnlyProp != null && iconOnlyProp.boolValue;
        bool hideUntilAnyInput = hideUntilAnyInputProp != null && hideUntilAnyInputProp.boolValue;

        // 0. EDITOR PREVIEW BAR
        DrawEditorPreviewBar();

        // 1. CORE DATA & INPUT
        showCore = DrawSectionHeader("Core Input & Text Data", showCore);
        if (showCore)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProp("inputAction");

                if (!iconOnly)
                {
                    EditorGUILayout.PropertyField(customTextProp, new GUIContent("Use Custom Inspector Text"));
                    if (!customText)
                    {
                        DrawProp("localizedInfo", "Localized Description");
                    }
                    else
                    {
                        MarkHandled("localizedInfo");
                    }
                }
                else
                {
                    MarkHandled("localizedInfo");
                }

                DrawProp("listenToInputAction", "Listen To Input Action");
            }
        }
        else
        {
            MarkHandled("inputAction", "localizedInfo", "listenToInputAction");
        }

        // 2. PREFIX TEXT SECTION (Independent of Hold!)
        if (!iconOnly)
        {
            DrawPrefixSection(showPrefixProp, showPrefix, customText);
        }
        else
        {
            MarkHandled("textPrefix", "localizedPrefix");
        }

        // 3. HOLD INTERACTION & PROGRESS BAR
        DrawHoldSection(isHoldingProp, isHolding, iconOnly, customText);

        // 4. AUTO-HIDE ON IDLE / CREDITS
        DrawAutoHideSection(hideUntilAnyInputProp, hideUntilAnyInput, isHolding);

        // 5. BUTTON & HOVER SCALE (ButtonInputInstructionUI)
        SerializedProperty buttonProp = FindAndMark("button");
        if (buttonProp != null)
        {
            showButtonSettings = DrawSectionHeader("Button & Hover / Press Scale", showButtonSettings);
            if (showButtonSettings)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.PropertyField(buttonProp);
                    DrawProp("animatedTextRect");
                    DrawProp("hoverScale");
                    DrawProp("pressScaleModifier");
                    DrawProp("tweenDuration");
                    DrawProp("tweenEase");
                }
            }
            else
            {
                MarkHandled("animatedTextRect", "hoverScale", "pressScaleModifier", "tweenDuration", "tweenEase");
            }
        }

        // 6. DISPLAY & PLATFORM VISIBILITY RULES
        showDisplayRules = DrawSectionHeader("Display & Platform Rules", showDisplayRules);
        if (showDisplayRules)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.PropertyField(iconOnlyProp);
                DrawProp("hideInputIconOnMobile");

                SerializedProperty hideNotCtrl = FindAndMark("hideEverythingIfNotController");
                SerializedProperty hideCtrl = FindAndMark("hideEverythingIfController");
                EditorGUILayout.PropertyField(hideNotCtrl);
                EditorGUILayout.PropertyField(hideCtrl);

                if (hideNotCtrl != null && hideCtrl != null && hideNotCtrl.boolValue && hideCtrl.boolValue)
                {
                    EditorGUILayout.HelpBox("Both 'Hide If Not Controller' and 'Hide If Controller' are checked — this UI will always be hidden!", MessageType.Warning);
                }

                DrawProp("ignoreTimeScale");
            }
        }
        else
        {
            MarkHandled("hideInputIconOnMobile", "hideEverythingIfNotController", "hideEverythingIfController", "ignoreTimeScale");
        }

        // 7. THEME & TYPOGRAPHY
        showTheme = DrawSectionHeader("Theme (Dark / Light Mode) & Typography", showTheme);
        if (showTheme)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (!iconOnly)
                {
                    DrawProp("textStyle", "Typography Profile");
                    if (showPrefix)
                    {
                        DrawProp("applyTypographyToPrefix", "Sync Prefix Font Size");
                    }
                    else
                    {
                        MarkHandled("applyTypographyToPrefix");
                    }
                    EditorGUILayout.Space(2);
                }
                else
                {
                    MarkHandled("textStyle", "applyTypographyToPrefix");
                }

                DrawProp("useAlternateStyle", "Use Alternate Style (Index 1)");
                DrawProp("applyAlternateStyleOnStart");

                if (buttonProp == null)
                {
                    DrawProp("themeTransitionDuration");
                }
                else
                {
                    MarkHandled("themeTransitionDuration");
                }

                EditorGUILayout.Space(4);
                SerializedProperty autoDiscoverProp = FindAndMark("autoDiscoverChildThemeChangers");
                EditorGUILayout.PropertyField(autoDiscoverProp, new GUIContent("Auto-Discover Child Theme Changers"));

                if (autoDiscoverProp != null && autoDiscoverProp.boolValue)
                {
                    EditorGUILayout.HelpBox("All child IThemeStyleable components (Color, Font, Sprite, Outline changers) will be styled automatically.", MessageType.Info);
                }

                EditorGUILayout.Space(2);
                EditorGUILayout.LabelField("Explicit Color & Font Changers", EditorStyles.boldLabel);

                if (showPrefix && !iconOnly)
                {
                    DrawProp("textPrefixColorChanger", "Prefix Text Color");
                    DrawProp("textPrefixFontChanger", "Prefix Text Font");
                }
                else
                {
                    MarkHandled("textPrefixColorChanger", "textPrefixFontChanger");
                }

                if (!iconOnly)
                {
                    DrawProp("textDescriptionColorChanger", "Description Text Color");
                    DrawProp("textDescriptionFontChanger", "Description Text Font");
                }
                else
                {
                    MarkHandled("textDescriptionColorChanger");
                    MarkHandled("textDescriptionFontChanger");
                }

                DrawProp("spriteInstructionBgColorChanger", "Key Badge BG Color");
                DrawProp("textInstructionColorChanger", "Key Badge Text Color");
                DrawProp("textInstructionFontChanger", "Key Badge Text Font");

                if (isHolding)
                {
                    EditorGUILayout.Space(2);
                    EditorGUILayout.LabelField("Hold Bar Theme Changers", EditorStyles.miniBoldLabel);
                    DrawProp("holdOutlineColorChanger", "Hold Outline Color");
                    DrawProp("holdFillColorChanger", "Hold Fill Color");
                }
                else
                {
                    MarkHandled("holdOutlineColorChanger", "holdFillColorChanger");
                }

                EditorGUILayout.Space(2);
                SerializedProperty extraProp = FindAndMark("extraThemeChangers");
                if (extraProp != null)
                {
                    EditorGUILayout.PropertyField(extraProp, new GUIContent("Extra IThemeStyleable Components"), includeChildren: true);
                    ValidateExtraThemeChangers(extraProp);
                }
            }
        }
        else
        {
            MarkHandled("textStyle", "applyTypographyToPrefix", "useAlternateStyle", "applyAlternateStyleOnStart",
                "themeTransitionDuration", "autoDiscoverChildThemeChangers",
                "textPrefixColorChanger", "textPrefixFontChanger",
                "textDescriptionColorChanger", "textDescriptionFontChanger",
                "spriteInstructionBgColorChanger", "textInstructionColorChanger", "textInstructionFontChanger",
                "holdOutlineColorChanger", "holdFillColorChanger", "extraThemeChangers");
        }

        // 8. COMPONENT REFERENCES
        showReferences = DrawSectionHeader("UI Component References", showReferences);
        if (showReferences)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProp("gamePadIconManager");
                DrawProp("textPrefix", "Prefix Text (Optional)");
                DrawProp("textInput", "Key Badge Text");
                DrawProp("imageInput", "Key Badge Icon");
                DrawProp("textInfo", "Description Text");
                DrawProp("horizontalLayoutGroup");
                DrawProp("contentSizeFitter");

                EditorGUILayout.Space(4);
                if (GUILayout.Button("Auto-Find Local Components"))
                {
                    AutoAssignLocalComponents();
                }
            }
        }
        else
        {
            MarkHandled("gamePadIconManager", "textPrefix", "textInput", "imageInput", "textInfo", "horizontalLayoutGroup", "contentSizeFitter");
        }

        // 9. AUTOMATIC FALLBACK FOR ANY FUTURE SUBCLASS FIELDS
        DrawRemainingSubclassProperties();

        serializedObject.ApplyModifiedProperties();
    }

    private static void ValidateExtraThemeChangers(SerializedProperty arrayProp)
    {
        for (int i = 0; i < arrayProp.arraySize; i++)
        {
            SerializedProperty elem = arrayProp.GetArrayElementAtIndex(i);
            if (elem.objectReferenceValue != null && !(elem.objectReferenceValue is IThemeStyleable))
            {
                EditorGUILayout.HelpBox($"Element {i} ({elem.objectReferenceValue.GetType().Name}) does not implement IThemeStyleable and will be ignored.", MessageType.Warning);
            }
        }
    }

    private void DrawEditorPreviewBar()
    {
        SerializedProperty previewCtrlProp = FindAndMark("editorPreviewController");
        if (previewCtrlProp == null) return;

        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Editor Preview Mode:", GUILayout.Width(135));
            bool current = previewCtrlProp.boolValue;
            int selected = GUILayout.Toolbar(current ? 1 : 0, new[] { "Keyboard / Mouse", "Gamepad" });
            if ((selected == 1) != current)
            {
                previewCtrlProp.boolValue = (selected == 1);
            }
        }
    }

    private void DrawPrefixSection(SerializedProperty showPrefixProp, bool showPrefix, bool customText)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.PropertyField(showPrefixProp, new GUIContent("Show Prefix Text (e.g., 'Hold', 'Press')"));

            if (showPrefix)
            {
                EditorGUI.indentLevel++;

                SerializedProperty prefixTextProp = FindAndMark("textPrefix");
                EditorGUILayout.PropertyField(prefixTextProp, new GUIContent("Prefix TMP_Text"));

                if (prefixTextProp != null && prefixTextProp.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("Assign your 'Prefix' TMP_Text child placed before InstructionPlaceholder.", MessageType.Info);
                }

                if (!customText)
                {
                    DrawProp("localizedPrefix", "Localized Prefix");
                }
                else
                {
                    MarkHandled("localizedPrefix");
                }

                EditorGUI.indentLevel--;
            }
            else
            {
                MarkHandled("textPrefix", "localizedPrefix");
            }
        }
    }

    private void DrawHoldSection(SerializedProperty isHoldingProp, bool isHolding, bool iconOnly, bool customText)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.PropertyField(isHoldingProp, new GUIContent("Require Hold Progress Bar"));

            if (isHolding)
            {
                EditorGUI.indentLevel++;

                SerializedProperty containerProp = FindAndMark("holdProgressContainer");
                SerializedProperty fillProp = FindAndMark("holdFillImage");

                EditorGUILayout.PropertyField(containerProp);
                EditorGUILayout.PropertyField(fillProp);

                if (fillProp != null && fillProp.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox("Assign a 'Hold Fill Image' (Image Type: Filled) to display visual hold progress.", MessageType.Info);
                }

                DrawProp("holdDuration");
                DrawProp("holdDecayRate");

                if (!iconOnly && !customText)
                {
                    DrawProp("showHoldPrefixInText", "Prepend '(Hold)' To Description");
                }
                else
                {
                    MarkHandled("showHoldPrefixInText");
                }

                EditorGUI.indentLevel--;
            }
            else
            {
                MarkHandled("holdProgressContainer", "holdFillImage",
                    "holdDuration", "holdDecayRate", "showHoldPrefixInText");
            }
        }
    }

    private void DrawAutoHideSection(SerializedProperty hideUntilAnyInputProp, bool hideUntilAnyInput, bool isHolding)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.PropertyField(hideUntilAnyInputProp, new GUIContent("Auto-Hide When Idle (Credits / Cutscene)"));

            if (hideUntilAnyInput)
            {
                EditorGUI.indentLevel++;

                SerializedProperty cgProp = FindAndMark("canvasGroup");
                EditorGUILayout.PropertyField(cgProp);

                if (cgProp != null && cgProp.objectReferenceValue == null)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.HelpBox("A CanvasGroup is required for Auto-Hide fading.", MessageType.Warning);
                        if (GUILayout.Button("Add / Fix", GUILayout.Width(75), GUILayout.Height(38)))
                        {
                            AddOrAssignCanvasGroup();
                        }
                    }
                }

                DrawProp("startHiddenOnEnable");
                DrawProp("idleHideDelay");
                DrawProp("fadeDuration");
                DrawProp("mouseWakeThreshold");

                if (!isHolding)
                {
                    DrawProp("requireVisibleToTriggerTap");
                }
                else
                {
                    MarkHandled("requireVisibleToTriggerTap");
                }

                EditorGUI.indentLevel--;
            }
            else
            {
                MarkHandled("canvasGroup", "startHiddenOnEnable", "idleHideDelay",
                    "fadeDuration", "mouseWakeThreshold", "requireVisibleToTriggerTap");
            }
        }
    }

    private void DrawRemainingSubclassProperties()
    {
        SerializedProperty iterator = serializedObject.GetIterator();
        bool enterChildren = true;
        bool drewHeader = false;

        while (iterator.NextVisible(enterChildren))
        {
            enterChildren = false;
            if (handledProperties.Contains(iterator.name)) continue;

            if (!drewHeader)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Additional Subclass Settings", EditorStyles.boldLabel);
                drewHeader = true;
            }

            EditorGUILayout.PropertyField(iterator, includeChildren: true);
        }
    }

    #region Helpers
    private SerializedProperty FindAndMark(string propName)
    {
        handledProperties.Add(propName);
        return serializedObject.FindProperty(propName);
    }

    private void MarkHandled(params string[] propNames)
    {
        for (int i = 0; i < propNames.Length; i++)
        {
            handledProperties.Add(propNames[i]);
        }
    }

    private void DrawProp(string propName, string customLabel = null)
    {
        SerializedProperty prop = FindAndMark(propName);
        if (prop == null) return;

        if (string.IsNullOrEmpty(customLabel))
            EditorGUILayout.PropertyField(prop, includeChildren: true);
        else
            EditorGUILayout.PropertyField(prop, new GUIContent(customLabel), includeChildren: true);
    }

    private static bool DrawSectionHeader(string title, bool state)
    {
        EditorGUILayout.Space(3);
        GUIStyle style = new GUIStyle(EditorStyles.foldoutHeader)
        {
            fontStyle = FontStyle.Bold
        };
        return EditorGUILayout.Foldout(state, title, toggleOnLabelClick: true, style);
    }

    private void AddOrAssignCanvasGroup()
    {
        foreach (Object obj in targets)
        {
            if (obj is InputInstructionUI ui && ui != null)
            {
                Undo.RecordObject(ui, "Assign CanvasGroup");
                if (!ui.TryGetComponent(out CanvasGroup cg))
                {
                    cg = Undo.AddComponent<CanvasGroup>(ui.gameObject);
                }
                SerializedObject so = new SerializedObject(ui);
                so.FindProperty("canvasGroup").objectReferenceValue = cg;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(ui);
            }
        }
    }

    private void AutoAssignLocalComponents()
    {
        foreach (Object obj in targets)
        {
            if (obj is InputInstructionUI ui && ui != null)
            {
                SerializedObject so = new SerializedObject(ui);

                AssignIfNull(so, "contentSizeFitter", ui.GetComponent<BetterContentSizeFitter>());
                AssignIfNull(so, "horizontalLayoutGroup", ui.GetComponentInChildren<UnityEngine.UI.HorizontalLayoutGroup>(true));
                AssignIfNull(so, "canvasGroup", ui.GetComponent<CanvasGroup>());
                AssignIfNull(so, "button", ui.GetComponent<UnityEngine.UI.Button>());

                Transform prefixChild = ui.transform.Find("Prefix");
                if (prefixChild != null)
                {
                    AssignIfNull(so, "textPrefix", prefixChild.GetComponent<TMP_Text>());
                }

                Transform holdContainerChild = ui.transform.Find("HoldProgressContainer");
                if (holdContainerChild != null)
                {
                    AssignIfNull(so, "holdProgressContainer", holdContainerChild.gameObject);
                }
                Transform descChild = ui.transform.Find("TextDescription");
                if (descChild != null)
                {
                    AssignIfNull(so, "textInfo", descChild.GetComponent<TMP_Text>());
                }

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(ui);
            }
        }
    }

    private static void AssignIfNull(SerializedObject so, string propName, Object component)
    {
        if (component == null) return;
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null && prop.objectReferenceValue == null)
        {
            prop.objectReferenceValue = component;
        }
    }
    #endregion
}
#endif
