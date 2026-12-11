using System;
using System.Collections.Specialized;
using System.Configuration;
using System.IO;
using System.Reflection;
using System.ServiceProcess;
using System.Threading;

namespace NHKService
{
    public partial class Service1 : ServiceBase
    {
        private Thread _worker;
        private readonly ManualResetEvent _stopEvent = new ManualResetEvent(false);
        private static readonly object _logLock = new object();

        public Service1()
        {
            InitializeComponent();
            GetConfigurationUsingSection();
        }

        public void OnDebug()
        {
            this.OnStart(null);
        }

        protected override void OnStart(string[] args)
        {
            _stopEvent.Reset();
            Version ver = Assembly.GetExecutingAssembly().GetName().Version;
            string verText = ver != null ? ver.ToString(3) : "1.0.0";
            WriteLog("Starting NHKService v" + verText + ".", false);

            _worker = new Thread(GetData);
            _worker.IsBackground = false;
            _worker.Start();
        }

        protected override void OnStop()
        {
            WriteLog("Stopping...", false);
            _stopEvent.Set();

            if (_worker != null && _worker.IsAlive)
            {
                _worker.Join(TimeSpan.FromSeconds(15));
            }

            WriteLog("Stopped.", false);
        }

        public void GetConfigurationUsingSection()
        {
            try
            {
                var applicationSettings = ConfigurationManager.GetSection("LocationConnection") as NameValueCollection;
                if (applicationSettings == null || applicationSettings.Count == 0)
                {
                    WriteLog("ERROR: LocationConnection configuration section is missing or empty.", true);
                    return;
                }

                foreach (var key in applicationSettings.AllKeys)
                {
                    if (string.IsNullOrEmpty(key))
                        continue;

                    switch (key.ToLower())
                    {
                        case "server":
                            db._SERVER = applicationSettings[key];
                            break;
                        case "db":
                            db._DB = applicationSettings[key];
                            break;
                        case "user":
                            db._USER = applicationSettings[key];
                            break;
                        case "pass":
                            db._PASS = applicationSettings[key];
                            break;
                        case "souce_path":
                        case "source_path":
                            db._SOURCE_PATH = applicationSettings[key];
                            break;
                        case "imported_path":
                            db._IMPORTED_PATH = applicationSettings[key];
                            break;
                        case "error_path":
                            db._ERROR_PATH = applicationSettings[key];
                            break;
                        case "timer":
                            int minutes;
                            if (int.TryParse(applicationSettings[key], out minutes) && minutes > 0)
                            {
                                db._TIMER = minutes * 60 * 1000;
                            }
                            else
                            {
                                db._TIMER = 60 * 1000;
                                WriteLog("Warning: Invalid Timer value '" + applicationSettings[key] + "', defaulting to 1 minute.", true);
                            }
                            break;
                        case "domain_username":
                            db.domain_username = applicationSettings[key];
                            break;
                        case "domain_password":
                            db.domain_password = applicationSettings[key];
                            break;
                    }
                }

                if (string.IsNullOrWhiteSpace(db._ERROR_PATH) && !string.IsNullOrWhiteSpace(db._SOURCE_PATH))
                {
                    string parent = Path.GetDirectoryName(db._SOURCE_PATH.TrimEnd('\\'));
                    if (!string.IsNullOrEmpty(parent))
                    {
                        db._ERROR_PATH = Path.Combine(parent, "Error");
                        WriteLog("Warning: Error_Path not configured; defaulting to '" + db._ERROR_PATH + "'.", true);
                    }
                }

                db.conn = "Data Source=" + db._SERVER + "; Initial Catalog=" + db._DB + "; User id=" + db._USER + "; Password=" + db._PASS + ";";
            }
            catch (Exception ex)
            {
                WriteLog("Configuration load error: " + ex.Message, true);
            }
        }

        public void GetData()
        {
            do
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(db._SOURCE_PATH) ||
                        string.IsNullOrWhiteSpace(db._IMPORTED_PATH) ||
                        string.IsNullOrWhiteSpace(db._ERROR_PATH))
                    {
                        WriteLog("ERROR: Source, Imported, or Error path is not configured.", true);
                    }
                    else
                    {
                        WriteLog("Source Path: " + db._SOURCE_PATH, false);
                        bool isNetworkPath = db._SOURCE_PATH.StartsWith("\\\\");
                        WriteLog("Is Network Path: " + isNetworkPath, false);

                        if (isNetworkPath)
                        {
                            WriteLog("Using Impersonation for network access | Username: " + db.domain_username, false);

                            string domain = "";
                            string username = db.domain_username ?? string.Empty;

                            if (username.Contains("\\"))
                            {
                                string[] parts = username.Split('\\');
                                domain = parts[0];
                                username = parts[1];
                            }
                            else if (username.Contains("."))
                            {
                                string[] parts = username.Split('.');
                                domain = parts[0];
                                username = parts[1];
                            }

                            using (new Impersonation(domain, username, db.domain_password))
                            {
                                WriteLog("Impersonation established.", false);
                                ProcessFiles();
                            }
                        }
                        else
                        {
                            WriteLog("Using local path.", false);
                            ProcessFiles();
                        }
                    }
                }
                catch (Exception ex)
                {
                    WriteLog("Exception Error: " + ex.Message, true);
                }
            }
            while (!_stopEvent.WaitOne(db._TIMER));
        }

        private void ProcessFiles()
        {
            if (!Directory.Exists(db._SOURCE_PATH))
            {
                WriteLog("ERROR: Source directory '" + db._SOURCE_PATH + "' does not exist!", true);
                return;
            }

            foreach (string filePath in Directory.EnumerateFiles(db._SOURCE_PATH, "*.csv"))
            {
                if (_stopEvent.WaitOne(0))
                {
                    WriteLog("Stop requested; halting file processing loop.", false);
                    break;
                }

                WriteLog("Processing file: " + filePath, false);

                try
                {
                    CsvImportProcessor.ProcessSingleFile(
                        filePath,
                        db.conn,
                        db._IMPORTED_PATH,
                        db._ERROR_PATH,
                        WriteLog);
                }
                catch (Exception ex)
                {
                    WriteLog("Unexpected error processing '" + filePath + "': " + ex.Message, true);
                }
            }
        }

        private static void WriteLog(string message, bool isError)
        {
            try
            {
                string folderName = isError ? "Error Logs" : "Logs";
                string folderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, folderName);
                Directory.CreateDirectory(folderPath);

                string filePath = Path.Combine(folderPath, "Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt");
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine;

                lock (_logLock)
                {
                    File.AppendAllText(filePath, line);
                }
            }
            catch
            {
                // Never allow logging failure to crash the Windows Service worker thread
            }
        }
    }
}
