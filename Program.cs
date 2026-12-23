using System;
using System.Windows.Forms;
using DJGopMixer.Forms;

namespace DJGopMixer
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
    }
}
