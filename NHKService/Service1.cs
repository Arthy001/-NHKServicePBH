using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NHKService
{
    public partial class Service1 : ServiceBase
    {
        Thread mworker;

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
            string strPath = AppDomain.CurrentDomain.BaseDirectory 
                + @"Logs\Log "+ DateTime.Now.ToString("yyyy-MM-dd") +".txt";

            System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Starting." + Environment.NewLine);

            mworker = new Thread(GetData);
            mworker.IsBackground = false;
            mworker.Start();
        }

        protected override void OnStop()
        {
            string strPath = AppDomain.CurrentDomain.BaseDirectory + @"Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
            System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Stopped." + Environment.NewLine);

        }

        public void GetConfigurationUsingSection()
        {
            /// Connection Location Tracking
            /// 
            try
            {
                var applicationSettings = ConfigurationManager.GetSection("LocationConnection") as NameValueCollection;
                if (applicationSettings.Count == 0)
                {
                    Console.WriteLine("Application Settings are not defined");
                }
                else
                {
                   // string strPath = AppDomain.CurrentDomain.BaseDirectory + @"Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                   // System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Read file configuration." + Environment.NewLine);

                    foreach (var key in applicationSettings.AllKeys)
                    {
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
                                db._SOURCE_PATH = applicationSettings[key];
                                break;
                            case "imported_path":
                                db._IMPORTED_PATH = applicationSettings[key];
                                break;
                            case "timer":
                                db._TIMER = Convert.ToInt32(applicationSettings[key]) * 60 * 1000;
                                break;
                            case "domain_username":
                                db.domain_username = applicationSettings[key];
                                break;
                            case "domain_password":
                                db.domain_password = applicationSettings[key];
                                break;
                        }
                    }

                    db.conn = "Data Source=" + db._SERVER + "; Initial Catalog=" + db._DB + "; User id=" + db._USER + "; Password=" + db._PASS + ";";

                }

            }
            catch
            { }
            

          
        }

        public void GetData()
        {

            bool ret = false;
            while (true)
            {

                try
                {
                    string url_path = AppDomain.CurrentDomain.BaseDirectory + @"Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                    System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Source Path: " + db._SOURCE_PATH  + Environment.NewLine);
                    

                    Boolean RET = false;
                    
                    // ตรวจสอบว่าเป็น network path หรือ local path
                    bool isNetworkPath = db._SOURCE_PATH.StartsWith("\\\\");
                    
                    System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Is Network Path: " + isNetworkPath + Environment.NewLine);
                    
                    if (isNetworkPath)
                    {
                        // ใช้ Impersonation สำหรับ network path (ทำงานได้กับ Windows Service)
                        System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Using Impersonation for network access" + Environment.NewLine);
                        System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Username: " + db.domain_username + Environment.NewLine);
                        
                        // แยก domain และ username
                        string domain = "";
                        string username = db.domain_username;
                        
                        if (db.domain_username.Contains("\\"))
                        {
                            string[] parts = db.domain_username.Split('\\');
                            domain = parts[0];
                            username = parts[1];
                        }
                        else if (db.domain_username.Contains("."))
                        {
                            // Format: DOMAIN.USERNAME
                            string[] parts = db.domain_username.Split('.');
                            domain = parts[0];
                            username = parts[1];
                        }

                        using (new Impersonation(domain, username, db.domain_password))
                        {
                            System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Impersonation established" + Environment.NewLine);
                            ProcessFiles(url_path, ref RET);
                        }
                    }
                    else
                    {
                        // ใช้ local path โดยตรง
                        System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Using local path" + Environment.NewLine);
                        
                        // ตรวจสอบว่า path มีอยู่จริงหรือไม่
                        if (!System.IO.Directory.Exists(db._SOURCE_PATH))
                        {
                            System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " ERROR: Directory does not exist!" + Environment.NewLine);
                            string errorPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                            System.IO.File.AppendAllText(errorPath, DateTime.Now.ToString("HH:mm:ss.fff") + " ERROR: Directory '" + db._SOURCE_PATH + "' does not exist!" + Environment.NewLine);
                        }
                        else
                        {
                            System.IO.File.AppendAllText(url_path, DateTime.Now.ToString("HH:mm:ss.fff") + " Directory exists, processing files..." + Environment.NewLine);
                            ProcessFiles(url_path, ref RET);
                        }
                    }

                    
                }
                catch (Exception ex)
                {
                    string strPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                    System.IO.File.AppendAllText(@strPath,  DateTime.Now.ToString("HH:mm:ss:fff") + " Exception Error " + ex.Message + Environment.NewLine);

                }

                

                Thread.Sleep(db._TIMER);

            }


        }

        private void ProcessFiles(string url_path, ref Boolean RET)
        {
            /// Read All files in Folder Path
            /// System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Foo.xml")
            foreach (string file in Directory.EnumerateFiles(db._SOURCE_PATH, "*.csv"))
            {
                string filePath = @file;
                string strPath = AppDomain.CurrentDomain.BaseDirectory + @"Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Read file " + file + "." + Environment.NewLine);

                        
                try
                {
                    DataTable dt = new DataTable();
                    string[] lines = System.IO.File.ReadAllLines(filePath);
                    if (lines.Length > 0)
                    {
                        //first line to create header
                        string firstLine = lines[0];
                        string[] headerLabels = firstLine.Split(',');
                        foreach (string headerWord in headerLabels)
                        {
                            dt.Columns.Add(new DataColumn(headerWord));
                        }
                        //For Data

                        try
                        {
                            for (int i = 1; i < lines.Length; i++)
                            {
                                string[] dataWords = SplitCSV(lines[i]);
                                DataRow dr = dt.NewRow();
                                int columnIndex = 0;
                                foreach (string headerWord in headerLabels)
                                {
                                    dr[headerWord] = dataWords[columnIndex++];
                                    //string str = dataWords[columnIndex];
                                            
                                }
                                dt.Rows.Add(dr);
                            }
                        }
                        catch
                        { }

                    }
                    if (dt.Rows.Count > 0)
                    {

                        //dataGridView1.DataSource = dt;
                        try
                        {
                            SqlTransaction objTrans = null;
                            //string date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                            using (SqlConnection connection = new SqlConnection(db.conn))
                            {
                                if (connection.State == ConnectionState.Open) connection.Close();
                                connection.Open();

                                SqlCommand command = connection.CreateCommand();
                                SqlTransaction transaction;

                                // Start a local transaction.
                                transaction = connection.BeginTransaction("SampleTransaction");

                                // Must assign both transaction object and connection
                                // to Command object for a pending local transaction
                                command.Connection = connection;
                                command.Transaction = transaction;
                                //  SqlCommand objCmd1 = new SqlCommand("insert into tblProject values(1, 'TestProject')", objConn);
                                //  SqlCommand objCmd2 = new SqlCommand("insert into tblProjectMember(MemberID, ProjectID) values(2, 1)", objConn);
                                try
                                {

                                    for (int i = 0; i <= dt.Rows.Count - 1; i++)
                                    {
                                        string barcode = dt.Rows[i]["barcode"].ToString();
                                        string site = dt.Rows[i]["site"].ToString();
                                        string supplier = dt.Rows[i]["supplier"].ToString();
                                        string sort_name = dt.Rows[i]["sort name"].ToString();
                                        string due = dt.Rows[i]["due"].ToString();
                                        string invoice_no = dt.Rows[i]["invoice no."].ToString();
                                        string branch = dt.Rows[i]["branch"].ToString();
                                        string order_no = dt.Rows[i]["order no."].ToString();
                                        string line = dt.Rows[i]["line"].ToString();
                                        string kb_no = dt.Rows[i]["kb no."].ToString();
                                        string code_no = dt.Rows[i]["code no."].ToString();
                                        string part_no = dt.Rows[i]["part no."].ToString();
                                        string description = dt.Rows[i]["description"].ToString();
                                        string qty = dt.Rows[i]["qty/pack"].ToString();
                                        string ship_qty = dt.Rows[i]["ship qty"].ToString();
                                        string asn_no = dt.Rows[i]["asn no."].ToString();
                                        string rfid = CREATE_RFID(barcode.Trim());

                                        String query = "INSERT INTO [order_detail] " +
                                            " ( [barcode] ,[site] ,[supplier] ,[sort_name]  ,[due] " +
                                            " , [invoice_no] ,[branch]  ,[order_no]  ,[line] ,[kb_no] " +
                                            " , [code_no] ,[part_no] ,[description]  ,[qty] ,[ship_qty] " +
                                            " , [asn_no], rfid , [create_date] ) " +
                                            "  VALUES ( @barcode, @site, @supplier, @sort_name, @due " +
                                            " , @invoice_no, @branch , @order_no , @line, @kb_no " +
                                            " , @code_no , @part_no, @description , @qty, @ship_qty " +
                                            " , @asn_no , @rfid , GETDATE()  )";


                                        command.Parameters.AddWithValue("@barcode", barcode.Trim());
                                        command.Parameters.AddWithValue("@site", site);
                                        command.Parameters.AddWithValue("@supplier", supplier);
                                        command.Parameters.AddWithValue("@sort_name", sort_name);
                                        command.Parameters.AddWithValue("@due", due);

                                        command.Parameters.AddWithValue("@invoice_no", invoice_no);
                                        command.Parameters.AddWithValue("@branch", branch);
                                        command.Parameters.AddWithValue("@order_no", order_no);
                                        command.Parameters.AddWithValue("@line", line);
                                        command.Parameters.AddWithValue("@kb_no", kb_no);

                                        command.Parameters.AddWithValue("@code_no", code_no);
                                        command.Parameters.AddWithValue("@part_no", part_no);
                                        command.Parameters.AddWithValue("@description", description);
                                        command.Parameters.AddWithValue("@qty", qty);
                                        command.Parameters.AddWithValue("@ship_qty", ship_qty);

                                        command.Parameters.AddWithValue("@asn_no", asn_no);
                                        command.Parameters.AddWithValue("@rfid", rfid);

                                        command.CommandText = query;
                                        command.ExecuteNonQuery();
                                        command.Parameters.Clear();


                                    } // End For

                                    transaction.Commit();

                                    //MessageBox.Show("ทำรายการเรียบร้อย.");
                                    RET = true;

                                    //dataGridView1.DataSource = null;
                                    //Add_Authorize();

                                }
                                catch (Exception ex)
                                {
                                    //MessageBox.Show("Commit Exception Type: " + ex.GetType());
                                    //MessageBox.Show("Message: " + ex.Message);

                                    strPath = AppDomain.CurrentDomain.BaseDirectory 
                                        + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                                    System.IO.File.AppendAllText(@strPath, 
                                        DateTime.Now.ToString("HH:mm:ss.fff")
                                        + " SQL Transaction Error " + ex.GetType()
                                        + " " + ex.Message + "." + Environment.NewLine);

                                          

                                    // Attempt to roll back the transaction.
                                    try
                                    {
                                        transaction.Rollback();
                                    }
                                    catch (Exception ex2)
                                    {
                                        // This catch block will handle any errors that may have occurred
                                        // on the server that would cause the rollback to fail, such as
                                        // a closed connection.
                                        //MessageBox.Show("Rollback Exception Type: " + ex2.GetType());
                                        //MessageBox.Show("Message: " + ex2.Message);

                                        strPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                                        System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Rollback  SQL Transaction Error "
                                            + ex2.GetType() + " " + ex2.Message + "." + Environment.NewLine);

                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            //MessageBox.Show("Error: " + ex.Message);
                            strPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                            System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Exception Error "
                                + ex.Message + "." + Environment.NewLine);

                        }

                    }
                }
                catch (Exception ex)
                {
                    //MessageBox.Show(ex.Message);
                    strPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                    System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Exception Error "
                        + ex.Message + "." + Environment.NewLine);
                }

                if (RET == true)
                {
                    //string strPath = AppDomain.CurrentDomain.BaseDirectory + @"Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                    System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + "Insert file '" + file + "' to database success." + Environment.NewLine);

                    //AddLine(richTextBox1, "Insert file '" + filePaths[i] + "' to database success.");
                    
                    // สร้าง destination file path
                    string fileName = System.IO.Path.GetFileName(file);
                    string destFile = System.IO.Path.Combine(db._IMPORTED_PATH, fileName);
                    
                    // Copy File
                    try
                    {
                        System.IO.File.Copy(file, destFile, true);
                        System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " ✓ Copy file SUCCESS: '" + file + "' -> '" + destFile + "'" + Environment.NewLine);
                    }
                    catch (Exception exCopy)
                    {
                        string errorPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                        System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " ✗ Copy file ERROR: " + exCopy.Message + Environment.NewLine);
                        System.IO.File.AppendAllText(errorPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Copy file ERROR: '" + file + "' -> '" + destFile + "' | " + exCopy.Message + Environment.NewLine);
                    }
                    
                    // Delete File
                    try
                    {
                        System.IO.File.Delete(file);
                        System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " ✓ Delete file SUCCESS: '" + file + "'" + Environment.NewLine);
                        System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " ✓ Move file COMPLETED: '" + file + "'" + Environment.NewLine);
                    }
                    catch (Exception exDelete)
                    {
                        string errorPath = AppDomain.CurrentDomain.BaseDirectory + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                        System.IO.File.AppendAllText(@strPath, DateTime.Now.ToString("HH:mm:ss.fff") + " ✗ Delete file ERROR: " + exDelete.Message + Environment.NewLine);
                        System.IO.File.AppendAllText(errorPath, DateTime.Now.ToString("HH:mm:ss.fff") + " Delete file ERROR: '" + file + "' | " + exDelete.Message + Environment.NewLine);
                    }

                }
                else
                {
                    strPath = AppDomain.CurrentDomain.BaseDirectory
                                    + @"Error Logs\Log " + DateTime.Now.ToString("yyyy-MM-dd") + ".txt";
                    System.IO.File.AppendAllText(@strPath,
                        DateTime.Now.ToString("HH:mm:ss.fff") + "Insert file " + file + " to database failed!" + Environment.NewLine);


                    //AddLine(richTextBox1, "Insert file '" + filePaths[i] + "' to database failed! ");
                }

            }
        }

        private void BindData(string filePath)
        {
            try
            {
                DataTable dt = new DataTable();
                string[] lines = System.IO.File.ReadAllLines(filePath);
                if (lines.Length > 0)
                {
                    //first line to create header
                    string firstLine = lines[0];
                    string[] headerLabels = firstLine.Split(',');
                    foreach (string headerWord in headerLabels)
                    {
                        dt.Columns.Add(new DataColumn(headerWord));
                    }
                    //For Data
                    for (int i = 1; i < lines.Length; i++)
                    {
                        string[] dataWords = SplitCSV(lines[i]);
                        DataRow dr = dt.NewRow();
                        int columnIndex = 0;
                        foreach (string headerWord in headerLabels)
                        {
                            dr[headerWord] = dataWords[columnIndex++];
                            string str = dataWords[columnIndex++];
                        }
                        dt.Rows.Add(dr);
                    }
                }
                if (dt.Rows.Count > 0)
                {
                    //dataGridView1.DataSource = dt;
                }
            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message);
            }


        }

        private string CREATE_RFID(string Barcode)
        {
            string RET = "";
            string RFID = Barcode;
            try
            {
                if (Barcode.Length < 24)
                {
                    for (int i = Barcode.Length; i <= 23; i++)
                    {
                        RFID = RFID + "0";
                    }

                }
                else
                {
                    RFID = Barcode;
                }

                RET = RFID;
            }
            catch (Exception ex)
            {
                RET = Barcode;
            }

            return RET;
        }

        static Regex csvSplit = new Regex("(?:^|,)(\"(?:[^\"]+|\"\")*\"|[^,]*)", RegexOptions.Compiled);

        public static string[] SplitCSV(string input)
        {

            List<string> list = new List<string>();
            string curr = null;
            foreach (Match match in csvSplit.Matches(input))
            {
                curr = match.Value;
                if (0 == curr.Length)
                {
                    list.Add("");
                }

                list.Add(curr.TrimStart(','));
            }

            return list.ToArray();
        }
        //public static string[] SplitCSV(string input)
        //{

        //    List<string> list = new List<string>();
        //    string curr = null;
        //    foreach (Match match in csvSplit.Matches(input))
        //    {
        //        curr = match.Value;
        //        if (0 == curr.Length)
        //        {
        //            list.Add("");
        //        }

        //        string str = curr.TrimStart(',');
        //        list.Add(curr.TrimStart(','));
        //    }

        //    return list.ToArray();
        //}
    }
}
