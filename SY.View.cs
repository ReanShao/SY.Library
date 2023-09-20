using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace SY.View
{
    public class SYConsole : Window, IComponentConnector
    {
        private delegate void InvokeDelegate(string str);

        private int CurLine = 0;

        private TextWriter def;

        private ConsoleOutputter outputter;

        internal ScrollViewer Scroll;

        internal TextBox TextBox;

        private bool _contentLoaded;

        public int MaxLine { get; set; }

        public SYConsole()
        {
            InitializeComponent();
            MaxLine = 50;
            def = Console.Out;
            outputter = new ConsoleOutputter();
            outputter.ConsoleAdd += outputter_ConsoleAdd;
            Console.SetOut(outputter);
            Console.WriteLine("Now,Console here!          (^・ω・^ )( ^・ω・^) ✧(≖ ◡ ≖✿) (^・ω・^ )( ^・ω・^)");
            base.Owner = Application.Current.MainWindow;
            base.Closed += SYConsole_Closed;
        }

        private void SYConsole_Closed(object sender, EventArgs e)
        {
            outputter.ConsoleAdd -= outputter_ConsoleAdd;
            outputter.Dispose();
            Console.Out.Close();
            Console.SetOut(def);
            Console.WriteLine("Now,Console here!          ヾ(\uffe3▽\uffe3)Bye~Bye~");
        }

        private void outputter_ConsoleAdd(object sender, ConsoleAddEventArgs e)
        {
            base.Dispatcher.BeginInvoke(new InvokeDelegate(Append), e.Str);
        }

        private void Append(string str)
        {
            if (str == "cls\r\n")
            {
                TextBox.Clear();
                CurLine = 0;
                return;
            }

            if (CurLine >= MaxLine)
            {
                TextBox.Clear();
                CurLine = 0;
            }

            CurLine++;
            TextBox.AppendText(str);
            if (!base.IsActive)
            {
                Scroll.ScrollToEnd();
            }
        }

        [DebuggerNonUserCode]
        [GeneratedCode("PresentationBuildTasks", "4.0.0.0")]
        public void InitializeComponent()
        {
            if (!_contentLoaded)
            {
                _contentLoaded = true;
                Uri resourceLocator = new Uri("/SYLibrary;component/view/SYconsole.xaml", UriKind.Relative);
                Application.LoadComponent(this, resourceLocator);
            }
        }

        [DebuggerNonUserCode]
        [GeneratedCode("PresentationBuildTasks", "4.0.0.0")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        void IComponentConnector.Connect(int connectionId, object target)
        {
            switch (connectionId)
            {
                case 1:
                    Scroll = (ScrollViewer)target;
                    break;
                case 2:
                    TextBox = (TextBox)target;
                    break;
                default:
                    _contentLoaded = true;
                    break;
            }
        }

        internal class ConsoleOutputter : TextWriter
        {
            private string line;

            public override Encoding Encoding => Encoding.UTF8;

            public event EventHandler<ConsoleAddEventArgs> ConsoleAdd;

            public override void Write(char value)
            {
                base.Write(value);
                line += value;
                if (value.ToString() == "\n")
                {
                    if (line != "" && line != "\r\n" && line != "\n" && this.ConsoleAdd != null)
                    {
                        this.ConsoleAdd(this, new ConsoleAddEventArgs(line));
                    }

                    line = "";
                }
            }
        }

        internal class ConsoleAddEventArgs : EventArgs
        {
            public string Str { get; private set; }

            public ConsoleAddEventArgs(string mStr)
            {
                Str = mStr;
            }
        }
    }
}
