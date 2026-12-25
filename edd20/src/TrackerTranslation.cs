using System;
using System.Windows.Forms;
using BaseUtils;

namespace RouteTrackerCommander
{
    internal static class TrackerTranslation
    {
        internal static string PanelTitle => "Route Tracker".Localize() + " — " + "Commander".Localize();

        internal static string Localize(this string english, string polishFallback = null)
        {
            var translator = TranslatorMkII.Instance;
            return FindTranslation(english) ??
                (polishFallback != null && translator.Translating &&
                 string.Equals(translator.Language, "polski-pl", StringComparison.OrdinalIgnoreCase) ? polishFallback : english);
        }

        internal static string FindTranslation(string english)
        {
            var translator = TranslatorMkII.Instance;
            if (!translator.Translating) return null;

            string missing = "! " + english + " !";
            if ((translator.TryGetValue(TranslatorMkII.SHAKey(english), out string translated) && IsTranslation(translated, missing)) ||
                (translator.TryGetValue(english.CalcSha(), out translated) && IsTranslation(translated, missing)))
                return translated;

            return null;
        }

        private static bool IsTranslation(string text, string missing) => !string.IsNullOrWhiteSpace(text) && text != missing;

        internal static string Distance(double distance) => $"{distance:N1} {"ly".Localize()}";

        internal static string RouteDistanceSuffix(string englishFormat, string label, double distance)
        {
            string format = FindTranslation(englishFormat);
            return format != null ? string.Format(format, distance) : $", {label.Localize()} {Distance(distance)}";
        }

        internal static void TranslateTooltips(ToolTip toolTip, Control control)
        {
            var text = toolTip.GetToolTip(control);
            if (!string.IsNullOrEmpty(text)) toolTip.SetToolTip(control, text.Localize());

            foreach (Control child in control.Controls) TranslateTooltips(toolTip, child);
        }
    }
}
