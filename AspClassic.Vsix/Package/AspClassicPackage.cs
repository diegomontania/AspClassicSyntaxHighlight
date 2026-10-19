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
using AspClassic.Vsix.Support;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using Microsoft.VisualStudio.Text.Outlining;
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
        private const int CollapseMethodsCommandId = 0x1002;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await base.InitializeAsync(cancellationToken, progress);
            try
            {
                if (await GetServiceAsync(typeof(IMenuCommandService)) is OleMenuCommandService mcs)
                {
                    mcs.AddCommand(new OleMenuCommand(OnGoToDefinition, new CommandID(CommandsGuid, GoToDefinitionCommandId)));
                    mcs.AddCommand(new OleMenuCommand(OnCollapseMethods, new CommandID(CommandsGuid, CollapseMethodsCommandId)));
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
                if (!TryGetActiveAspView(out var view)) return;
                Microsoft.VisualStudio.Shell.ThreadHelper.ThrowIfNotOnUIThread();
                AspClassic.Vsix.IntelliSense.AspNavigation.Navigate(
                    view, view.Caret.Position.BufferPosition);
            }
            catch
            {
                // comandos nunca podem quebrar o editor
            }
        }

        // Colapso explícito dos métodos (Ctrl+Shift+M), sem depender do
        // Ctrl+M, Ctrl+O nativo nem de seleção. O predicado é a flag que o
        // tagger marca em Sub/Function/Property: o mesmo critério do comando
        // do editor, mas com um atalho de uma tecla só.
        private void OnCollapseMethods(object sender, EventArgs e)
        {
            try
            {
                if (!TryGetActiveAspView(out var view)) return;
                ThreadHelper.ThrowIfNotOnUIThread();

                var cm = GetService(typeof(SComponentModel)) as IComponentModel;
                var manager = cm?.DefaultExportProvider
                    .GetExportedValue<IOutliningManagerService>()
                    .GetOutliningManager(view);
                if (manager == null) return;

                manager.Enabled = true;
                var snapshot = view.TextSnapshot;
                manager.CollapseAll(
                    new SnapshotSpan(snapshot, 0, snapshot.Length),
                    c => c.Tag != null && c.Tag.IsImplementation);
            }
            catch
            {
                // comandos nunca podem quebrar o editor
            }
        }

        // View ativa, apenas quando hospeda um .asp de disco: os comandos desta
        // extensão não podem fazer nada em editor de outra linguagem.
        private bool TryGetActiveAspView(out IWpfTextView view)
        {
            view = null;
            var textManager = GetService(typeof(SVsTextManager)) as IVsTextManager;
            if (textManager == null) return false;
            textManager.GetActiveView(1, null, out IVsTextView vsView);
            if (vsView == null) return false;

            var cm = GetService(typeof(SComponentModel)) as IComponentModel;
            var adapter = cm?.DefaultExportProvider.GetExportedValue<IVsEditorAdaptersFactoryService>();
            view = adapter?.GetWpfTextView(vsView);
            if (view == null) return false;
            return AspBufferLocator.TryFind(view, out _, out _);
        }
    }
}
