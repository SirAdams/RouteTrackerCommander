using System.Windows.Forms;
using BaseUtils;

namespace RouteTrackerCommander
{
    internal static class TrackerTranslation
    {
        internal static string PanelTitle => "Route Tracker".Localize() + " — " + "Commander".Localize();

        internal static string Localize(this string english)
        {
            var translator = TranslatorMkII.Instance;
            if (translator.Translating &&
                (translator.TryGetValue(TranslatorMkII.SHAKey(english), out string translated) ||
                 translator.TryGetValue(english.CalcSha(), out translated)) &&
                !string.IsNullOrEmpty(translated) && translated != "! " + english + " !")
                return translated;

            return english;
        }

        internal static void TranslateTooltips(ToolTip toolTip, Control control)
        {
            var text = toolTip.GetToolTip(control);
            if (!string.IsNullOrEmpty(text)) toolTip.SetToolTip(control, text.Localize());

            foreach (Control child in control.Controls) TranslateTooltips(toolTip, child);
        }
    }
}
