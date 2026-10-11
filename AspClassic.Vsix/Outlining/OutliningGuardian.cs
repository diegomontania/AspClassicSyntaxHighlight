using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using System.Windows.Threading;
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
        // O nome da option era string mágica repetida em três pontos; agora é
        // uma constante só.
        internal const string OptionSuppressOutlining = "SuppressOutlining";

        // Atrasos deliberados: o WebForms só termina de montar o buffer depois
        // que a view é criada, e desliga o outlining nesse meio-tempo.
        internal const int Atraso1Ms = 5000;
        internal const int Atraso2Ms = 15000;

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
                var manager = _outliningService.GetOutliningManager(textView);
                new Guardiao(textView, manager);
            }
            catch
            {
                // guardião nunca pode quebrar o editor
            }
        }

        // Corpo do guardião, aplicado na criação e reaplicado pelas duas
        // tarefas atrasadas. Interno para o teste poder exercitá-lo sem
        // esperar os 5 s/15 s — é o mesmo corpo que roda de verdade.
        internal static void Reaplicar(IWpfTextView view, IOutliningManager manager)
        {
            // A view pode ter fechado entre o agendamento e a execução: mexer
            // na option de uma view descartada (e reabilitar o manager dela)
            // não tem efeito útil.
            if (view == null || view.IsClosed) return;
            view.Options.SetOptionValue(OptionSuppressOutlining, false);
            // O setter está na interface PÚBLICA IOutliningManager. A versão
            // anterior usava reflection sobre o tipo concreto e checava null:
            // se o VS renomeasse a propriedade, o guardião virava no-op
            // silencioso. Pela interface, um rename futuro vira erro de
            // compilação.
            if (manager != null) manager.Enabled = true;
        }

        // Mantido vivo pelas assinaturas que faz; ele mesmo as desfaz no
        // Closed. Métodos nomeados (e não lambdas anônimos) porque um lambda
        // não pode ser removido depois: o handler continuaria rodando sobre
        // uma view já fechada. E o manager é do serviço de outlining, não da
        // view — cada view criada deixava mais um handler acumulado nele.
        internal sealed class Guardiao
        {
            private readonly IWpfTextView _view;
            private readonly IOutliningManager _manager;

            // Dispatcher da thread que criou a view (o ctor roda no fio de UI).
            // É por ele que a aplicação sai da pilha de criação e é nele que a
            // tarefa atrasada — que termina numa thread do pool — entrega o
            // trabalho.
            private readonly Dispatcher _dispatcher;

            internal Guardiao(IWpfTextView view, IOutliningManager manager)
            {
                _view = view;
                _manager = manager;
                _dispatcher = Dispatcher.CurrentDispatcher;

                view.Closed += OnViewClosed;
                if (manager != null) manager.OutliningEnabledChanged += OnOutliningEnabledChanged;

                // A aplicação imediata NÃO é síncrona de propósito. Este ctor
                // roda dentro de WpfTextView.Initialize
                // (BindContentTypeSpecificAssets) e o diff viewer escuta
                // EditorOptionsChanged: escrever a option aqui reentra no
                // DifferenceViewer que ainda está montando o host da direita
                // (EnsureRightHost -> DiffControl.AddAsRowToGrid) e o VS estoura
                // "Specified element is already the logical child of another
                // element" — medido no ActivityLog da instância Experimental,
                // abrindo dois .asp com /diff. Agendada, a escrita acontece com
                // a view já montada e o mesmo contrato vale.
                AplicarNoDispatcher();

                // Fire-and-forget deliberado: o retorno é descartado porque
                // nada espera por eles.
                _ = ReaplicarAposAsync(Atraso1Ms);
                _ = ReaplicarAposAsync(Atraso2Ms);
            }

            private void OnOutliningEnabledChanged(object sender, OutliningEnabledEventArgs e)
            {
                if (!e.Enabled) _manager.Enabled = true;
            }

            private void OnViewClosed(object sender, EventArgs e)
            {
                _view.Closed -= OnViewClosed;
                if (_manager != null) _manager.OutliningEnabledChanged -= OnOutliningEnabledChanged;
            }

            private async Task ReaplicarAposAsync(int delayMs)
            {
                try
                {
                    await Task.Delay(delayMs).ConfigureAwait(false);
                    AplicarNoDispatcher();
                }
                catch
                {
                    // guardião nunca pode quebrar o editor
                }
            }

            // Entrega a aplicação ao dispatcher da view. Existe por dois
            // motivos: (1) adiar — escrever a option na pilha de criação é o
            // que quebra o diff viewer; (2) IEditorOptions é afinado pela
            // thread de UI, e a tarefa atrasada termina numa thread do pool
            // (ConfigureAwait(false)) — escrever de lá era escrever fora do fio
            // de UI, com o catch (R8) escondendo a falha e transformando o
            // guardião atrasado em no-op silencioso.
            //
            // O VSTHRD001 pede JoinableTaskFactory.SwitchToMainThreadAsync, que
            // NÃO serve aqui: já estamos no fio de UI, e ele completa síncrono
            // nesse caso — traria a reentrância de volta. O que se quer é
            // adiamento (Background roda depois da operação corrente do
            // dispatcher) e BeginInvoke não bloqueia: não há risco de deadlock.
#pragma warning disable VSTHRD001
            private void AplicarNoDispatcher()
            {
                if (_dispatcher == null || _dispatcher.HasShutdownStarted) return;
                try
                {
                    _ = _dispatcher.BeginInvoke(AplicarComGuarda, DispatcherPriority.Background);
                }
                catch
                {
                    // dispatcher em desligamento (VS fechando)
                }
            }
#pragma warning restore VSTHRD001

            // O delegate agendado roda solto no dispatcher: se estourasse ali,
            // a exceção subiria para o handler de exceções não tratadas do
            // dispatcher e derrubaria o VS.
            private void AplicarComGuarda()
            {
                try
                {
                    Reaplicar(_view, _manager);
                }
                catch
                {
                    // guardião nunca pode quebrar o editor
                }
            }
        }

        private static bool IsAspDocument(IWpfTextView textView)
        {
            return AspClassic.Vsix.Support.AspBufferLocator.TryFind(textView, out _, out _);
        }
    }
}
