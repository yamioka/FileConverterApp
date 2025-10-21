using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FileConverterApp
{
    internal static class Program
    {
        private static Mutex _mutex;
        /// <summary>
        /// Главная точка входа для приложения.
        /// </summary>
        [STAThread]
        static void Main()
        {
            string mutexName = "Local\\FileConverterApp_SingleInstance_2025";
            _mutex = new Mutex(true, mutexName, out bool createdNew);

            if (!createdNew)
            {
                // Уже запущена — выходим тихо
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ApplicationExit += (s, e) =>
            {
                _mutex?.ReleaseMutex();
                _mutex?.Dispose();
            };

            Application.Run(new Form1());
        }
    }
}
