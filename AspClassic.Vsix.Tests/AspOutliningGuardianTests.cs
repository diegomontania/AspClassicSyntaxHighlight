using System.Reflection;
using AspClassic.Vsix.Outlining;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Outlining;
using Xunit;

namespace AspClassic.Vsix.Tests
{
    /// <summary>
    /// V9: o guardião do outlining. Ele só existe por causa de uma race do
    /// host WebForms (que desliga o outlining manager durante a inicialização
    /// do documento), então o que dá para pinar em teste é o contrato dele:
    /// reabilitar o manager, nunca quebrar o editor, e NÃO deixar handler preso
    /// no manager — que é do serviço, não da view, e por isso acumulava um
    /// handler por view criada.
    ///
    /// O corpo reaplicado é exercitado direto (é o mesmo que as tarefas de
    /// 5 s/15 s chamam); o agendamento em si não é esperado em teste.
    /// </summary>
    public class AspOutliningGuardianTests
    {
        private static TextBufferForTests BufferAsp()
        {
            var buffer = new TextBufferForTests("<% If a Then %>\r\n<% End If %>");
            buffer.Properties.AddProperty(
                typeof(ITextDocument), TextDocumentForTests.Create(@"C:\proj\a.asp"));
            return buffer;
        }

        private static OutliningGuardian.Guardiao Criar(ViewForTests view,
            OutliningManagerForTests manager)
        {
            return new OutliningGuardian.Guardiao(view.Wpf, manager);
        }

        // Conta os handlers de OutliningEnabledChanged. O duplo precisa do
        // campo real: o guardião assina por delegate, e o teste mede quantos
        // sobraram depois do Closed.
        private static int HandlersNoManager(OutliningManagerForTests manager)
        {
            var campo = typeof(OutliningManagerForTests).GetField(
                "OutliningEnabledChanged", BindingFlags.Instance | BindingFlags.NonPublic);
            var d = (System.Delegate)campo.GetValue(manager);
            return d == null ? 0 : d.GetInvocationList().Length;
        }

        [Fact]
        public void ViewCriada_ReabilitaOManagerEZeraASuppressOutlining()
        {
            Sta.Run(() =>
            {
                var buffer = BufferAsp();
                var options = new OptionsForTests();
                var (view, _, _) = ViewForTestsFactory.Nova(buffer, 0, options);
                var manager = new OutliningManagerForTests();
                manager.Enabled = false; // o WebForms desligou durante o init
                manager.Escritas = 0;

                Criar(view, manager);

                Assert.True(manager.Enabled); // o guardião religou
                Assert.Equal(1, manager.Escritas);
                Assert.False((bool)options.GetOptionValue(
                    OutliningGuardian.OptionSuppressOutlining));
            });
        }

        [Fact]
        public void EventoDoManager_Desligando_Reabilita()
        {
            Sta.Run(() =>
            {
                var (view, _, _) = ViewForTestsFactory.Nova(BufferAsp(), 0);
                var manager = new OutliningManagerForTests();
                Criar(view, manager);
                var antes = manager.Escritas;

                manager.Enabled = false; // o editor desliga de novo, depois

                Assert.True(manager.Enabled);
                Assert.True(manager.Escritas > antes);
            });
        }

        [Fact]
        public void ViewFechada_NaoDeixaHandlerNoManager()
        {
            Sta.Run(() =>
            {
                var (view, _, _) = ViewForTestsFactory.Nova(BufferAsp(), 0);
                var manager = new OutliningManagerForTests();
                Criar(view, manager);
                Assert.Equal(1, HandlersNoManager(manager));

                view.RaiseClosed();

                // O manager é do serviço de outlining e sobrevive à view: sem
                // desassinar, cada view criada no IDE deixava mais um handler
                // apontando para uma view morta.
                Assert.Equal(0, HandlersNoManager(manager));
            });
        }

        [Fact]
        public void ViewFechada_TarefaAtrasada_NaoTocaMaisNaView()
        {
            Sta.Run(() =>
            {
                var buffer = BufferAsp();
                var options = new OptionsForTests();
                var (view, _, _) = ViewForTestsFactory.Nova(buffer, 0, options);
                var manager = new OutliningManagerForTests();
                manager.Enabled = false;
                Criar(view, manager);

                // É o corpo das tarefas de 5 s/15 s, executado na hora. Sem a
                // guarda de IsClosed ele reprovisiona a option de uma view
                // descartada e escreve num manager já liberado pelo editor —
                // o SetOptionValue/Enabled acima lançariam.
                view.IsClosed = true;
                options.Escritos.Clear();
                manager.Descarregar();
                manager.Escritas = 0;

                OutliningGuardian.Reaplicar(view.Wpf, manager);

                Assert.Empty(options.Escritos);
                Assert.True(manager.Descartado);
                Assert.Equal(0, manager.Escritas);
            });
        }

        [Fact]
        public void ViewNula_NaoLanca()
        {
            OutliningGuardian.Reaplicar(null, new OutliningManagerForTests());
        }

        [Fact]
        public void ManagerNulo_NaoLanca()
        {
            Sta.Run(() =>
            {
                var buffer = BufferAsp();
                var (view, _, _) = ViewForTestsFactory.Nova(buffer, 0);

                // GetOutliningManager devolve null quando o serviço não tem
                // manager para a view: o guardião não pode estourar por isso.
                OutliningGuardian.Reaplicar(view.Wpf, null);
                Criar(view, null);
            });
        }
    }
}
