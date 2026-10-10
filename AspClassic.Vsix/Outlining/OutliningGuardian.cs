using System;
using System.ComponentModel.Composition;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Outlining;
using Microsoft.VisualStudio.Utilities;

namespace AspClassic.Vsix.Outlining
{
    // Guardião do outlining: o editor WebForms desliga o outlining manager
    // moderno durante a inicialização do documento (Enabled=false expande
    // TODAS as regiões colapsadas e zera os tags — race não determinística
    // que ora deixa o arquivo sem glifos, ora desfaz colapsos). Também
    // reseta a option "SuppressOutlining" que suprime a entrega de tags.
    // Sem isto, o outlining desta extensão é intermitente no host WebForms.
    [Export(typeof(IWpfTextViewCreationListener))]
    [ContentType("any")]
    [TextViewRole(PredefinedTextViewRoles.Document)]
    internal sealed class OutliningGuardian : IWpfTextViewCreationListener
    {
        [ImportingConstructor]
        internal OutliningGuardian(IOutliningManagerService outliningService)
        {
            _outliningService = outliningService;
        }

        private readonly IOutliningManagerService _outliningService;

        public void TextViewCreated(IWpfTextView textView)
        {
            try
            {
                if (!IsAspDocument(textView)) return;
                textView.Options.SetOptionValue("SuppressOutlining", false);
                var manager = _outliningService.GetOutliningManager(textView);
                if (manager == null) return;
                manager.OutliningEnabledChanged += (s, e) =>
                {
                    if (!e.Enabled) ReEnable(manager);
                };
                var view = textView;
                // Fire-and-forget deliberado: os atrasos existem para reaplicar
                // o estado depois que o WebForms terminar de montar o buffer.
                // O retorno é descartado porque nada espera por eles.
                _ = ScheduleAsync(() => { view.Options.SetOptionValue("SuppressOutlining", false); ReEnable(manager); }, 5000);
                _ = ScheduleAsync(() => { view.Options.SetOptionValue("SuppressOutlining", false); ReEnable(manager); }, 15000);
            }
            catch
            {
                // guardião nunca pode quebrar o editor
            }
        }

        private static async Task ScheduleAsync(Action action, int delayMs)
        {
            try
            {
                await Task.Delay(delayMs);
                action();
            }
            catch
            {
                // guardião nunca pode quebrar o editor
            }
        }

        private static void ReEnable(IOutliningManager manager)
        {
            try
            {
                // A classe é internal no editor; o setter é público na classe.
                var prop = manager.GetType().GetProperty("Enabled", BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.GetValue(manager) is bool enabled && !enabled)
                    prop.SetValue(manager, true);
            }
            catch
            {
                // guardião nunca pode quebrar o editor
            }
        }

        private static bool IsAspDocument(IWpfTextView textView)
        {
            return AspClassic.Vsix.Support.AspBufferLocator.TryFind(textView, out _, out _);
        }
    }
}
