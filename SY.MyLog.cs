using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace SY.MyLog
{
    public class MyTraceListener : TraceListener
    {
        private object DebugLogLock = new object();
        public string FilePath { get; private set; }

        public override void Write(string message)
        {
            SaveDebugLog(message);
        }

        public override void WriteLine(string message)
        {
            SaveDebugLog(message);
        }

        public async void SaveDebugLog(string message)
        {
            Task Task_SaveLog = Task.Run(delegate
            {
                try
                {
                    lock (DebugLogLock)
                    {
                        if (!Directory.Exists(FilePath + DateTime.Now.ToString("yyyy-MM")))
                        {
                            Directory.CreateDirectory(FilePath + DateTime.Now.ToString("yyyy-MM"));
                        }

                        File.AppendAllText(FilePath + DateTime.Now.ToString("yyyy-MM") + "/" + DateTime.Now.ToString("yyyy-MM-dd") + ".log", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss    ") + message + Environment.NewLine);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("SaveDebugLog:" + ex.Message);
                }
            });
            await Task_SaveLog;
        }

        public override void Write(object o, string category)
        {
            string text = "";
            if (!string.IsNullOrWhiteSpace(category))
            {
                text = category + " : ";
            }

            if (o is Exception)
            {
                Exception ex = (Exception)o;
                text = text + ex.Message + Environment.NewLine;
                text += ex.StackTrace;
            }
            else if (o != null)
            {
                text = o.ToString();
            }

            WriteLine(text);
        }
    }
}
