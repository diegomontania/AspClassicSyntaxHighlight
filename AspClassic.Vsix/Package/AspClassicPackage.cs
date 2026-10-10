using System;
using System.ComponentModel.Design;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AspClassic.Core.Declarations;
using AspClassic.Core.Model;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Editor;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.TextManager.Interop;

namespace AspClassic.Vsix
{
    // Pacote mínimo: existe para o pkgdef gerado registrar o binding path da
    // pasta da extensão (resolução de AspClassic.Core.dll pelas partes MEF)
    // e para o comando Go To Definition (Ctrl+Shift+F12) do Marco 6b.
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [System.Runtime.InteropServices.Guid(AspClassicPackage.PackageGuidString)]
    [ProvideBindingPath]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    public sealed class AspClassicPackage : AsyncPackage
    {
        public const string PackageGuidString = "8F3C2B6A-1D4E-4A7B-9C5E-3F6A2B8D1E47";

        private static readonly Guid CommandsGuid = new Guid("5A1E2B3C-9D4E-4F5A-8B6C-7D8E9F0A1B2C");
        private const int GoToDefinitionCommandId = 0x1001;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await base.InitializeAsync(cancellationToken, progress);
            try
            {
                if (await GetServiceAsync(typeof(IMenuCommandService)) is OleMenuCommandService mcs)
                {
                    mcs.AddCommand(new OleMenuCommand(OnGoToDefinition, new CommandID(CommandsGuid, GoToDefinitionCommandId)));
                }
            }
            catch
            {
                // comandos nunca podem quebrar o editor
            }
        }

        private void OnGoToDefinition(object sender, EventArgs e)
        {
            // R8: falhar sem quebrar o editor.
            try
            {
                var textManager = GetService(typeof(SVsTextManager)) as IVsTextManager;
                if (textManager == null) return;
                textManager.GetActiveView(1, null, out IVsTextView vsView);
                if (vsView == null) return;

                var cm = GetService(typeof(SComponentModel)) as IComponentModel;
                var adapter = cm?.DefaultExportProvider.GetExportedValue<IVsEditorAdaptersFactoryService>();
                var view = adapter?.GetWpfTextView(vsView);
                if (view == null) return;

                Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
                AspClassic.Vsix.IntelliSense.AspNavigation.Navigate(
                    view, view.Caret.Position.BufferPosition);
            }
            catch
            {
                // comandos nunca podem quebrar o editor
            }
        }
    }
}
