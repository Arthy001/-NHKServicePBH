using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceProcess;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NHKService
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        /// 
        /// 

        //[STAThread]
        //static void Main()
        //{
        //    Application.EnableVisualStyles();
        //    Application.SetCompatibleTextRenderingDefault(false);
        //    Application.Run(new Form1());
        //}

        static void Main()
        {
            ServiceBase[] ServicesToRun;
            ServicesToRun = new ServiceBase[]
            {
                new Service1()
            };
            ServiceBase.Run(ServicesToRun);
        }


        //        [STAThread]
        //        static void Main()
        //        {

        //#if DEBUG
        //            Service1 myService = new Service1();
        //            myService.OnDebug();
        //            System.Threading.Thread.Sleep(System.Threading.Timeout.Infinite);

        //#else
        //                    ServiceBase[] ServicesToRun;
        //                    ServicesToRun = new ServiceBase[]
        //                    {
        //                        new Service1()
        //                    };
        //                    ServiceBase.Run(ServicesToRun);
        //#endif
        //            Application.EnableVisualStyles();
        //            Application.SetCompatibleTextRenderingDefault(false);
        //            Application.Run(new Form1());
        //        }
    }
}
