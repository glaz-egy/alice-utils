using UnityEngine;

namespace network.alicelab.unityutils.workspace
{
    internal sealed class WorkspaceThemePalette
    {
        internal const int CurrentVersion = 1;
        internal const int Custom = 3;
        private static readonly WorkspaceThemePalette Native = new WorkspaceThemePalette(Color.clear, new WorkspaceControlColors(), null);
        private static readonly WorkspaceThemePalette Dark = CreatePreset(
            new Color32(12, 14, 18, 100), new Color32(46, 49, 55, 225), new Color32(39, 42, 48, 225),
            new Color32(67, 71, 79, 210), new Color32(30, 33, 38, 210), new Color32(50, 54, 62, 220), new Color32(228, 231, 237, 255));
        private static readonly WorkspaceThemePalette Blue = CreatePreset(
            new Color32(24, 47, 78, 96), new Color32(48, 66, 92, 225), new Color32(43, 59, 80, 225),
            new Color32(63, 88, 121, 215), new Color32(31, 46, 65, 210), new Color32(50, 70, 98, 220), new Color32(227, 238, 255, 255));

        internal readonly Color Tint;
        internal readonly WorkspaceControlColors Controls;
        internal readonly Color? Text;
        internal bool HasEffect => Tint.a > 0 || Controls.HasColor || Text.HasValue;

        internal Color PickerBackground(bool dark)
        {
            var native = WorkspaceWindow.BackgroundColor(dark);
            if (Tint.a > 0) return Color.Lerp(native, new Color(Tint.r, Tint.g, Tint.b), Tint.a);
            var accent = Controls.projectToolbar.a > 0 ? Controls.projectToolbar : Controls.DropdownColor;
            return Color.Lerp(native, new Color(accent.r, accent.g, accent.b), accent.a * .4f);
        }

        internal WorkspaceThemePalette(Color tint, WorkspaceControlColors controls, Color? text)
        {
            Tint = tint;
            Controls = controls;
            Text = text;
        }

        private static WorkspaceThemePalette CreatePreset(Color tint, Color header, Color component, Color buttons, Color fields, Color tabs, Color text) =>
            new WorkspaceThemePalette(tint, new WorkspaceControlColors
            {
                inspectorHeader = header,
                componentHeader = component,
                buttons = buttons,
                fields = fields,
                tabs = tabs,
                projectToolbar = header,
                sdkBuildPanel = component,
                sdkIssueCard = component
            }, text);

        internal static WorkspaceThemePalette Resolve(WorkspaceAppearanceSettings settings)
        {
            switch (settings.theme)
            {
                case 1: return Dark;
                case 2: return Blue;
                case Custom:
                    var color = settings.accent;
                    color.a = Mathf.Clamp01(settings.editorOverlayOpacity);
                    return new WorkspaceThemePalette(color, settings.controlColors ?? Native.Controls,
                        settings.useCustomTextColor ? settings.textColor : (Color?)null);
                default: return Native;
            }
        }

        internal void SaveAsCustom(WorkspaceAppearanceSettings settings)
        {
            settings.theme = Custom;
            settings.themePaletteVersion = CurrentVersion;
            settings.accent = Tint;
            settings.editorOverlayOpacity = Tint.a;
            settings.controlColors = Controls;
            settings.useCustomTextColor = Text.HasValue;
            if (Text.HasValue) settings.textColor = Text.Value;
        }

        internal static void Migrate(WorkspaceAppearanceSettings settings)
        {
            if (settings.themePaletteVersion >= CurrentVersion) return;
            if (settings.theme != Custom && (settings.controlColors?.HasColor == true || settings.useCustomTextColor))
            {
                var tint = settings.theme == 2 ? new Color(.15f, .45f, .8f) : Color.black;
                tint.a = settings.theme == 0 ? 0 : settings.editorOverlayOpacity;
                new WorkspaceThemePalette(tint, settings.controlColors ?? new WorkspaceControlColors(),
                    settings.useCustomTextColor ? settings.textColor : (Color?)null).SaveAsCustom(settings);
            }
            settings.themePaletteVersion = CurrentVersion;
        }
    }
}
