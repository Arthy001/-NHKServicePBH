using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NHKService
{
    public partial class Form1 : Form
    {
        private static string ACTION_FLAG = "0";
        private string connectionServer = "Data Source = .; Initial Catalog = NHK; User ID = sa; Password= sa";

        public Form1()
        {
            InitializeComponent();
            GetConfigurationUsingSection();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            Control.CheckForIllegalCrossThreadCalls = false;
        }

        private void btBroseSource_Click(object sender, EventArgs e)
        {
            
            FolderBrowserDialog folderBrowserDialog1 = new FolderBrowserDialog();
            folderBrowserDialog1.SelectedPath = txtSourcePath.Text;
            if (folderBrowserDialog1.ShowDialog() == DialogResult.OK)
            {
                txtSourcePath.Text = folderBrowserDialog1.SelectedPath;
            }  

        }

        public void GetConfigurationUsingSection()
        {
            /// Connection Location Tracking 
            var applicationSettings = ConfigurationManager.GetSection("LocationConnection") as NameValueCollection;
            if (applicationSettings.Count == 0)
            {
                Console.WriteLine("Application Settings are not defined");
            }
            else
            {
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
                    }
                }

                db.conn = "Data Source=" + db._SERVER + "; Initial Catalog=" + db._DB + "; User id=" + db._USER + "; Password=" + db._PASS + ";";

            }


        }

        private void btBrowseImported_Click(object sender, EventArgs e)
        {
            FolderBrowserDialog folderBrowserDialog1 = new FolderBrowserDialog();
            folderBrowserDialog1.SelectedPath = txtImportedPath.Text;
            if (folderBrowserDialog1.ShowDialog() == DialogResult.OK)
            {
                txtImportedPath.Text = folderBrowserDialog1.SelectedPath;
            }
        }

        private void btBrowseExported_Click(object sender, EventArgs e)
        {
            //FolderBrowserDialog folderBrowserDialog1 = new FolderBrowserDialog();
            //folderBrowserDialog1.SelectedPath = txtExportedPath.Text;
            //if (folderBrowserDialog1.ShowDialog() == DialogResult.OK)
            //{
            //    txtExportedPath.Text = folderBrowserDialog1.SelectedPath;
            //}
        }

        private void btBrowseError_Click(object sender, EventArgs e)
        {
            //FolderBrowserDialog folderBrowserDialog1 = new FolderBrowserDialog();
            //folderBrowserDialog1.SelectedPath = txtErrorPath.Text;
            //if (folderBrowserDialog1.ShowDialog() == DialogResult.OK)
            //{
            //    txtErrorPath.Text = folderBrowserDialog1.SelectedPath;
            //}
        }

        Thread mworker;

        private void btStart_Click(object sender, EventArgs e)
        {
            //timer1.Enabled = true;
            //timer1.Start();
            //ImportFile();
            mworker = new Thread(GetWeight);
            mworker.IsBackground = false;
            mworker.Start();

        }

        public void GetWeight()
        {           
            while(true)
            {
                try
                {
                    richTextBox1.AppendText(DateTime.Now.ToString() + Environment.NewLine);


                }
                catch (Exception ex)
                {
                    richTextBox1.AppendText(DateTime.Now.ToString() + " " + ex.Message + Environment.NewLine);
                }

                Thread.Sleep(db._TIMER);

            }


        }

        private void btStop_Click(object sender, EventArgs e)
        {

            
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            if (ACTION_FLAG == "0")
            {
            }
            else
            {
            }
        }

        private void ImportFile()
        {
            try
            {
                string sourcePath = @txtSourcePath.Text ;
                string destinationPath = @txtImportedPath.Text;

                string[] filePaths = Directory.GetFiles(sourcePath, "*.csv");
                for (int i = 0; i <= filePaths.Length - 1; i++)
                {

                    string sourceFile = filePaths[i];
                    //MessageBox.Show(filePaths[i]);

                    string destinationFile = destinationPath + @"\" + Path.GetFileName(filePaths[i]);

                    
                    Boolean RET =  Insert_Data(sourceFile);

                    if (RET == true)
                    {
                        AddLine(richTextBox1, "Insert file '" + filePaths[i] + "' to database success.");
                        // Copy File
                        System.IO.File.Copy(sourceFile, destinationFile, true);
                        //MessageBox.Show("Copy file '" + filePaths[i] + "' Success.");
                        AddLine(richTextBox1, "Copy file '" + filePaths[i] + "' success.");

                        ///Delete File
                        System.IO.File.Delete(sourceFile);
                        //MessageBox.Show("Delete file '" + filePaths[i] + "' Success.");
                        AddLine(richTextBox1, "Delete file '" + filePaths[i] + "' success.");
                    }
                    else
                    {
                        AddLine(richTextBox1, "Insert file '" + filePaths[i] + "' to database failed! ");
                    }

                }

            }
            catch (Exception ex)
            {
                //MessageBox.Show(ex.Message);
                AddLine(richTextBox1, "Error: " + ex.Message);
            }
        }

        private void AddLine(RichTextBox RTB, string line)
        {

            if (RTB.InvokeRequired)
            {
                //string MSG = line.ToString();
                RTB.Invoke(new Action(() => RTB.AppendText(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ")  + line + Environment.NewLine)));
            }
            else
            {

                //string MSG = line.ToString();
                RTB.AppendText(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") +  line + Environment.NewLine);
            }


        }

        private void button1_Click(object sender, EventArgs e)
        {
            dataGridView1.DataSource = null;
            BindData(@txtPath.Text);
            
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
                        //string[] dataWords =  lines[i].Split(',');
                        string[] dataWords =SplitCSV(lines[i]);
                        //(",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)")
                        DataRow dr = dt.NewRow();
                        int columnIndex = 0;
                        foreach (string headerWord in headerLabels)
                        {
                            dr[headerWord] = dataWords[columnIndex++];
                            string str = columnIndex.ToString();
                        }
                        dt.Rows.Add(dr);
                    }
                }
                if (dt.Rows.Count > 0)
                {
                    dataGridView1.DataSource = dt;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
            

        }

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

        private void button2_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFile = new OpenFileDialog();
            if (openFile.ShowDialog() == DialogResult.OK)
            {
                txtPath.Text = openFile.FileName;
            }

        }

        static Regex csvSplit = new Regex("(?:^|,)(\"(?:[^\"]+|\"\")*\"|[^,]*)", RegexOptions.Compiled);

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

        

        private void button3_Click(object sender, EventArgs e)
        {
            try
            {
                DataTable dt = new DataTable();
                string[] lines = System.IO.File.ReadAllLines(@txtPath.Text);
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
                                dr[headerWord] = dataWords[columnIndex];
                                string str = dataWords[columnIndex];
                                columnIndex++;
                            }
                            dt.Rows.Add(dr);
                        }
                    }
                    catch
                    { }
                    
                }
                if (dt.Rows.Count > 0)
                {

                    dataGridView1.DataSource = dt;
                    //try
                    //{
                    //    SqlTransaction objTrans = null;
                    //    //string date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    //    using (SqlConnection connection = new SqlConnection(connectionServer))
                    //    {

                    //        connection.Open();

                    //        SqlCommand command = connection.CreateCommand();
                    //        SqlTransaction transaction;

                    //        // Start a local transaction.
                    //        transaction = connection.BeginTransaction("SampleTransaction");

                    //        // Must assign both transaction object and connection
                    //        // to Command object for a pending local transaction
                    //        command.Connection = connection;
                    //        command.Transaction = transaction;
                    //        //  SqlCommand objCmd1 = new SqlCommand("insert into tblProject values(1, 'TestProject')", objConn);
                    //        //  SqlCommand objCmd2 = new SqlCommand("insert into tblProjectMember(MemberID, ProjectID) values(2, 1)", objConn);
                    //        try
                    //        {

                    //            for (int i = 0; i <= dt.Rows.Count - 1; i++)
                    //            {
                    //                string barcode = dt.Rows[i]["barcode"].ToString();
                    //                string site = dt.Rows[i]["site"].ToString();
                    //                string supplier = dt.Rows[i]["supplier"].ToString();
                    //                string sort_name = dt.Rows[i]["sort name"].ToString();
                    //                string due = dt.Rows[i]["due"].ToString();
                    //                string invoice_no = dt.Rows[i]["invoice no."].ToString();
                    //                string branch = dt.Rows[i]["branch"].ToString();
                    //                string order_no = dt.Rows[i]["order no."].ToString();
                    //                string line = dt.Rows[i]["line"].ToString();
                    //                string kb_no = dt.Rows[i]["kb no."].ToString();
                    //                string code_no = dt.Rows[i]["code no."].ToString();
                    //                string part_no = dt.Rows[i]["part no."].ToString();
                    //                string description = dt.Rows[i]["description"].ToString();
                    //                string qty = dt.Rows[i]["qty/pack"].ToString();
                    //                string ship_qty = dt.Rows[i]["ship qty"].ToString();
                    //                string asn_no = dt.Rows[i]["asn no."].ToString();
                    //                string rfid = dt.Rows[i]["rfid"].ToString();

                    //                String query = "INSERT INTO [order_detail] " +
                    //                    " ( [barcode] ,[site] ,[supplier] ,[sort_name]  ,[due] " +
                    //                    " , [invoice_no] ,[branch]  ,[order_no]  ,[line] ,[kb_no] " +
                    //                    " , [code_no] ,[part_no] ,[description]  ,[qty] ,[ship_qty] " +
                    //                    " , [asn_no], rfid ) " +
                    //                    "  VALUES ( @barcode, @site, @supplier, @sort_name, @due " +
                    //                    " , @invoice_no, @branch , @order_no , @line, @kb_no " +
                    //                    " , @code_no , @part_no, @description , @qty, @ship_qty " +
                    //                    " , @asn_no , @rfid )";


                    //                command.Parameters.AddWithValue("@barcode", barcode);
                    //                command.Parameters.AddWithValue("@site", site);
                    //                command.Parameters.AddWithValue("@supplier", supplier);
                    //                command.Parameters.AddWithValue("@sort_name", sort_name);
                    //                command.Parameters.AddWithValue("@due", due);

                    //                command.Parameters.AddWithValue("@invoice_no", invoice_no);
                    //                command.Parameters.AddWithValue("@branch", branch);
                    //                command.Parameters.AddWithValue("@order_no", order_no);
                    //                command.Parameters.AddWithValue("@line", line);
                    //                command.Parameters.AddWithValue("@kb_no", kb_no);

                    //                command.Parameters.AddWithValue("@code_no", code_no);
                    //                command.Parameters.AddWithValue("@part_no", part_no);
                    //                command.Parameters.AddWithValue("@description", description);
                    //                command.Parameters.AddWithValue("@qty", qty);
                    //                command.Parameters.AddWithValue("@ship_qty", ship_qty);

                    //                command.Parameters.AddWithValue("@asn_no", asn_no);
                    //                command.Parameters.AddWithValue("@rfid", rfid);

                    //                command.CommandText = query;
                    //                command.ExecuteNonQuery();
                    //                command.Parameters.Clear();


                    //            } // End For

                    //            transaction.Commit();

                    //            MessageBox.Show("ทำรายการเรียบร้อย.");

                    //            //dataGridView1.DataSource = null;
                    //            //Add_Authorize();

                    //        }
                    //        catch (Exception ex)
                    //        {
                    //            MessageBox.Show("Commit Exception Type: " + ex.GetType());
                    //            MessageBox.Show("Message: " + ex.Message);

                    //            // Attempt to roll back the transaction.
                    //            try
                    //            {
                    //                transaction.Rollback();
                    //            }
                    //            catch (Exception ex2)
                    //            {
                    //                // This catch block will handle any errors that may have occurred
                    //                // on the server that would cause the rollback to fail, such as
                    //                // a closed connection.
                    //                MessageBox.Show("Rollback Exception Type: " + ex2.GetType());
                    //                MessageBox.Show("Message: " + ex2.Message);
                    //            }
                    //        }
                    //    }
                    //}
                    //catch (Exception ex)
                    //{
                    //    MessageBox.Show("Error: " +ex.Message);
                    //}
                    
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }

            //string[] value = SplitCSV("111,222,\"33,44,55\",666,\"77,88\",\"99\"");
            //for (int i = 0; i <= value.Length - 1; i++)
            //{
            //    AddLine(richTextBox1, value[i]);
            //}
        }

        private Boolean Insert_Data(string file_path)
        {
            Boolean RET = false;
            try
            {
                DataTable dt = new DataTable();
                string[] lines = System.IO.File.ReadAllLines(@file_path);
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
                                dr[headerWord] = dataWords[columnIndex];
                                //string str = dataWords[columnIndex];
                                columnIndex++;
                            }
                            dt.Rows.Add(dr);
                        }
                    }
                    catch
                    { }

                }
                if (dt.Rows.Count > 0)
                {

                    dataGridView1.DataSource = dt;
                    try
                    {
                        SqlTransaction objTrans = null;
                        //string date = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        using (SqlConnection connection = new SqlConnection(connectionServer))
                        {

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
                                MessageBox.Show("Commit Exception Type: " + ex.GetType());
                                MessageBox.Show("Message: " + ex.Message);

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
                                    MessageBox.Show("Rollback Exception Type: " + ex2.GetType());
                                    MessageBox.Show("Message: " + ex2.Message);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error: " + ex.Message);
                    }

                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }

            return RET;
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

        private void button4_Click(object sender, EventArgs e)
        {
            //string barcode = "200100004085360000000000";
            //textBox1.Text =  CREATE_RFID(barcode);
            try
            {
                foreach (string file in Directory.EnumerateFiles(@txtSourcePath.Text, "*.csv"))
                {
                    MessageBox.Show(@file.ToString()); 
                    string contents = File.ReadAllText(file);
                    //MessageBox.Show(contents);

                    string path = @file;
                    BindData(@path);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void button5_Click(object sender, EventArgs e)
        {
            string str = "\"ACENTECH.CO.,LTD.\"";
            SplitCSV(str);
        }
    }
}
