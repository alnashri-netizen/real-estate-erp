using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace RealEstateErp
{
    public class Program
    {
        public static void Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;

            int port = 5080;
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length)
                {
                    int.TryParse(args[i + 1], out port);
                    i++;
                }
                else if (args[i] == "--dir" && i + 1 < args.Length)
                {
                    baseDir = args[i + 1];
                    i++;
                }
            }

            string webRoot = Path.Combine(baseDir, "wwwroot");
            var store = new DataStore(baseDir);
            var engine = new ErpEngine(store);
            var server = new SimpleHttpServer(port, webRoot, engine.HandleRequest);

            server.Start();
            Console.WriteLine("RealEstateERP V3.0 Server running at http://127.0.0.1:" + port + "/");
            Console.WriteLine("Data Dir: " + store.DataDir);
            Console.WriteLine("Press Ctrl+C to stop.");

            var quitEvent = new ManualResetEvent(false);
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                quitEvent.Set();
            };
            quitEvent.WaitOne();
            server.Stop();
        }
    }
}
