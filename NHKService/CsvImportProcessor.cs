using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace NHKService
{
    public class CsvOrderRow
    {
        public int RowNumber { get; set; }
        public string RawRow { get; set; }
        public string Barcode { get; set; }
        public string Site { get; set; }
        public string Supplier { get; set; }
        public string SortName { get; set; }
        public string Due { get; set; }
        public string InvoiceNo { get; set; }
        public string Branch { get; set; }
        public string OrderNo { get; set; }
        public string Line { get; set; }
        public string KbNo { get; set; }
        public string CodeNo { get; set; }
        public string PartNo { get; set; }
        public string Description { get; set; }
        public string Qty { get; set; }
        public string ShipQty { get; set; }
        public string AsnNo { get; set; }
        public string Rfid { get; set; }
    }

    public class ImportErrorItem
    {
        public int RowNumber { get; set; }
        public string ErrorType { get; set; }
        public string ColumnName { get; set; }
        public string InvalidValue { get; set; }
        public string Barcode { get; set; }
        public string InvoiceNo { get; set; }
        public string OrderNo { get; set; }
        public string Line { get; set; }
        public string ErrorMessage { get; set; }
        public string RawRow { get; set; }
    }

    public class ImportLogRecord
    {
        public string FileName { get; set; }
        public string MovedFilePath { get; set; }
        public string Status { get; set; }
        public int TotalRows { get; set; }
        public int ErrorRows { get; set; }
        public string ErrorSummary { get; set; }
        public List<ImportErrorItem> Errors { get; set; } = new List<ImportErrorItem>();
    }

    public enum FileProcessOutcome
    {
        Success,
        MovedToError,
        RetryLater
    }

    /// <summary>
    /// Handles CSV parsing, pre-validation, duplicate barcode detection,
    /// transactional SQL insertion, safe file movement, and DB error logging.
    /// </summary>
    public static class CsvImportProcessor
    {
        public static readonly string[] RequiredHeaders = new[]
        {
            "barcode",
            "site",
            "supplier",
            "sort name",
            "due",
            "invoice no.",
            "branch",
            "order no.",
            "line",
            "kb no.",
            "code no.",
            "part no.",
            "description",
            "qty/pack",
            "ship qty",
            "asn no."
        };

        private static readonly HashSet<int> TransientSqlErrorNumbers = new HashSet<int>
        {
            -2,    // Client timeout
            -1,    // Connection broken
            20,    // Instance does not support encryption
            64,    // Connection error
            233,   // Connection initialization error
            1205,  // Deadlock victim
            4060,  // Cannot open database
            10053, // Transport-level error
            10054, // Connection forcibly closed
            10060, // Network timeout
            40197, // Service encountered an error processing the request
            40501, // Service is currently busy
            40613, // Database unavailable
            49918,
            49919,
            49920
        };

        /// <summary>
        /// Parses a single RFC-4180 CSV line into fields, handling quotes and escaped double quotes.
        /// </summary>
        public static string[] ParseCsvLine(string line)
        {
            if (line == null)
                return Array.Empty<string>();

            List<string> fields = new List<string>();
            StringBuilder current = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            current.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        fields.Add(current.ToString());
                        current.Clear();
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
            }

            fields.Add(current.ToString());
            return fields.ToArray();
        }

        public static string CreateRfid(string barcode)
        {
            if (string.IsNullOrEmpty(barcode))
                return string.Empty;

            return barcode.Length < 24 ? barcode.PadRight(24, '0') : barcode;
        }

        /// <summary>
        /// Validates header structure, data types, and in-file duplicate barcodes across all rows.
        /// </summary>
        public static void ValidateAndParseLines(
            string[] lines,
            out List<CsvOrderRow> validRows,
            out int totalDataRows,
            out List<ImportErrorItem> errors)
        {
            validRows = new List<CsvOrderRow>();
            totalDataRows = 0;
            errors = new List<ImportErrorItem>();

            if (lines == null || lines.Length == 0 || lines.All(string.IsNullOrWhiteSpace))
            {
                errors.Add(new ImportErrorItem
                {
                    RowNumber = 1,
                    ErrorType = "MISSING_HEADER",
                    ColumnName = null,
                    ErrorMessage = "CSV file is empty or contains no data."
                });
                return;
            }

            string headerLine = lines[0].TrimStart('\uFEFF');
            string[] headers = ParseCsvLine(headerLine);
            Dictionary<string, int> headerIndexMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < headers.Length; i++)
            {
                string colName = headers[i].Trim();
                if (!string.IsNullOrEmpty(colName) && !headerIndexMap.ContainsKey(colName))
                {
                    headerIndexMap[colName] = i;
                }
            }

            List<string> missingHeaders = RequiredHeaders
                .Where(req => !headerIndexMap.ContainsKey(req))
                .ToList();

            if (missingHeaders.Count > 0)
            {
                errors.Add(new ImportErrorItem
                {
                    RowNumber = 1,
                    ErrorType = "MISSING_HEADER",
                    ColumnName = string.Join(", ", missingHeaders),
                    InvalidValue = headerLine,
                    ErrorMessage = "Missing required CSV header column(s): " + string.Join(", ", missingHeaders),
                    RawRow = lines[0]
                });
                return;
            }

            Dictionary<string, int> seenBarcodes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 1; i < lines.Length; i++)
            {
                string rawLine = lines[i];
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                totalDataRows++;
                int rowNumber = i + 1;
                string[] values = ParseCsvLine(rawLine);

                if (values.Length != headers.Length)
                {
                    errors.Add(new ImportErrorItem
                    {
                        RowNumber = rowNumber,
                        ErrorType = "INVALID_COLUMN_COUNT",
                        InvalidValue = values.Length.ToString(CultureInfo.InvariantCulture),
                        ErrorMessage = string.Format(
                            CultureInfo.InvariantCulture,
                            "Column count mismatch: expected {0} columns, found {1}.",
                            headers.Length,
                            values.Length),
                        RawRow = rawLine
                    });
                    continue;
                }

                string GetVal(string col) => values[headerIndexMap[col]].Trim();

                string barcode = GetVal("barcode");
                string due = GetVal("due");
                string invoiceNo = GetVal("invoice no.");
                string orderNo = GetVal("order no.");
                string lineVal = GetVal("line");
                string qty = GetVal("qty/pack");
                string shipQty = GetVal("ship qty");

                bool rowHasError = false;

                if (string.IsNullOrWhiteSpace(barcode))
                {
                    errors.Add(CreateRowError(rowNumber, "INVALID_FORMAT", "barcode", barcode,
                        barcode, invoiceNo, orderNo, lineVal, "Barcode cannot be empty.", rawLine));
                    rowHasError = true;
                }
                else
                {
                    int firstRow;
                    if (seenBarcodes.TryGetValue(barcode, out firstRow))
                    {
                        errors.Add(CreateRowError(rowNumber, "DUPLICATE_IN_FILE", "barcode", barcode,
                            barcode, invoiceNo, orderNo, lineVal,
                            string.Format(CultureInfo.InvariantCulture,
                                "Duplicate barcode '{0}' within CSV file (first seen at row {1}).",
                                barcode, firstRow),
                            rawLine));
                        rowHasError = true;
                    }
                    else
                    {
                        seenBarcodes[barcode] = rowNumber;
                    }
                }

                if (!IsValidDateValue(due))
                {
                    errors.Add(CreateRowError(rowNumber, "INVALID_FORMAT", "due", due,
                        barcode, invoiceNo, orderNo, lineVal,
                        string.Format(CultureInfo.InvariantCulture, "Invalid date format for 'due': '{0}'.", due),
                        rawLine));
                    rowHasError = true;
                }

                if (!IsValidNumericValue(qty))
                {
                    errors.Add(CreateRowError(rowNumber, "INVALID_FORMAT", "qty/pack", qty,
                        barcode, invoiceNo, orderNo, lineVal,
                        string.Format(CultureInfo.InvariantCulture, "Invalid numeric format for 'qty/pack': '{0}'.", qty),
                        rawLine));
                    rowHasError = true;
                }

                if (!IsValidNumericValue(shipQty))
                {
                    errors.Add(CreateRowError(rowNumber, "INVALID_FORMAT", "ship qty", shipQty,
                        barcode, invoiceNo, orderNo, lineVal,
                        string.Format(CultureInfo.InvariantCulture, "Invalid numeric format for 'ship qty': '{0}'.", shipQty),
                        rawLine));
                    rowHasError = true;
                }

                if (!rowHasError)
                {
                    validRows.Add(new CsvOrderRow
                    {
                        RowNumber = rowNumber,
                        RawRow = rawLine,
                        Barcode = barcode,
                        Site = GetVal("site"),
                        Supplier = GetVal("supplier"),
                        SortName = GetVal("sort name"),
                        Due = due,
                        InvoiceNo = invoiceNo,
                        Branch = GetVal("branch"),
                        OrderNo = orderNo,
                        Line = lineVal,
                        KbNo = GetVal("kb no."),
                        CodeNo = GetVal("code no."),
                        PartNo = GetVal("part no."),
                        Description = GetVal("description"),
                        Qty = qty,
                        ShipQty = shipQty,
                        AsnNo = GetVal("asn no."),
                        Rfid = CreateRfid(barcode)
                    });
                }
            }

            if (totalDataRows == 0 && errors.Count == 0)
            {
                errors.Add(new ImportErrorItem
                {
                    RowNumber = 1,
                    ErrorType = "INVALID_FORMAT",
                    ErrorMessage = "CSV file contains a header but zero data rows.",
                    RawRow = lines[0]
                });
            }
        }

        /// <summary>
        /// Checks all parsed barcodes against [Order_Detail] in batches so every duplicate row is reported at once.
        /// </summary>
        public static List<ImportErrorItem> FindDuplicateBarcodesInDb(SqlConnection connection, List<CsvOrderRow> rows)
        {
            List<ImportErrorItem> duplicates = new List<ImportErrorItem>();
            if (rows == null || rows.Count == 0)
                return duplicates;

            HashSet<string> existingBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> uniqueBarcodes = rows
                .Select(r => r.Barcode)
                .Where(b => !string.IsNullOrWhiteSpace(b))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            const int batchSize = 500;
            for (int offset = 0; offset < uniqueBarcodes.Count; offset += batchSize)
            {
                List<string> batch = uniqueBarcodes.Skip(offset).Take(batchSize).ToList();
                using (SqlCommand cmd = connection.CreateCommand())
                {
                    List<string> paramNames = new List<string>(batch.Count);
                    for (int i = 0; i < batch.Count; i++)
                    {
                        string paramName = "@b" + i;
                        paramNames.Add(paramName);
                        cmd.Parameters.AddWithValue(paramName, batch[i]);
                    }

                    cmd.CommandText = "SELECT DISTINCT [barcode] FROM [Order_Detail] WHERE [barcode] IN (" +
                                      string.Join(", ", paramNames) + ")";

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string found = reader["barcode"].ToString().Trim();
                            existingBarcodes.Add(found);
                        }
                    }
                }
            }

            foreach (CsvOrderRow row in rows)
            {
                if (existingBarcodes.Contains(row.Barcode))
                {
                    duplicates.Add(CreateRowError(
                        row.RowNumber,
                        "DUPLICATE_IN_DB",
                        "barcode",
                        row.Barcode,
                        row.Barcode,
                        row.InvoiceNo,
                        row.OrderNo,
                        row.Line,
                        string.Format(CultureInfo.InvariantCulture,
                            "Duplicate barcode '{0}' already exists in [Order_Detail].", row.Barcode),
                        row.RawRow));
                }
            }

            return duplicates;
        }

        public static bool IsTransientSqlException(SqlException ex)
        {
            if (ex == null)
                return false;

            foreach (SqlError err in ex.Errors)
            {
                if (TransientSqlErrorNumbers.Contains(err.Number))
                    return true;
            }

            return TransientSqlErrorNumbers.Contains(ex.Number);
        }

        public static bool IsFileLocked(string filePath)
        {
            try
            {
                using (FileStream stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    return stream.Length < 0;
                }
            }
            catch (IOException)
            {
                return true;
            }
        }

        /// <summary>
        /// Moves a file to the target folder, appending a unique timestamp suffix if a file with the same name exists.
        /// </summary>
        public static string MoveFileSafely(string sourceFile, string destinationFolder)
        {
            Directory.CreateDirectory(destinationFolder);

            string fileName = Path.GetFileName(sourceFile);
            string destFile = Path.Combine(destinationFolder, fileName);

            if (File.Exists(destFile))
            {
                string nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
                string ext = Path.GetExtension(fileName);
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                destFile = Path.Combine(destinationFolder, nameWithoutExt + "_" + stamp + ext);

                int counter = 1;
                while (File.Exists(destFile))
                {
                    destFile = Path.Combine(destinationFolder, nameWithoutExt + "_" + stamp + "_" + counter + ext);
                    counter++;
                }
            }

            File.Move(sourceFile, destFile);
            return destFile;
        }

        /// <summary>
        /// Processes a single CSV file with atomic Transaction Rollback on any validation or SQL data error.
        /// </summary>
        public static FileProcessOutcome ProcessSingleFile(
            string filePath,
            string connectionString,
            string importedPath,
            string errorPath,
            Action<string, bool> writeLog)
        {
            string fileName = Path.GetFileName(filePath);

            if (IsFileLocked(filePath))
            {
                writeLog(string.Format("Skip locked file (in use): '{0}'", filePath), false);
                return FileProcessOutcome.RetryLater;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(filePath, Encoding.UTF8);
            }
            catch (IOException ioEx)
            {
                writeLog(string.Format("IO error reading '{0}' (will retry): {1}", filePath, ioEx.Message), true);
                return FileProcessOutcome.RetryLater;
            }
            catch (Exception ex)
            {
                writeLog(string.Format("Failed to read '{0}': {1}", filePath, ex.Message), true);
                return MoveToErrorAndLogDb(filePath, fileName, errorPath, connectionString, 0,
                    new List<ImportErrorItem>
                    {
                        new ImportErrorItem
                        {
                            RowNumber = 1,
                            ErrorType = "INVALID_FORMAT",
                            ErrorMessage = "Failed to read file: " + ex.Message
                        }
                    }, writeLog);
            }

            List<CsvOrderRow> validRows;
            int totalDataRows;
            List<ImportErrorItem> validationErrors;
            ValidateAndParseLines(lines, out validRows, out totalDataRows, out validationErrors);

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    if (validRows.Count > 0)
                    {
                        List<ImportErrorItem> dbDuplicates = FindDuplicateBarcodesInDb(connection, validRows);
                        validationErrors.AddRange(dbDuplicates);
                    }

                    if (validationErrors.Count > 0)
                    {
                        validationErrors = validationErrors.OrderBy(e => e.RowNumber).ToList();
                        return MoveToErrorAndLogDb(
                            filePath,
                            fileName,
                            errorPath,
                            connectionString,
                            totalDataRows,
                            validationErrors,
                            writeLog);
                    }

                    SqlTransaction transaction = connection.BeginTransaction("NHKOrderImport");
                    CsvOrderRow currentRow = null;

                    try
                    {
                        const string insertQuery =
                            "INSERT INTO [order_detail] " +
                            " ( [barcode], [site], [supplier], [sort_name], [due] " +
                            " , [invoice_no], [branch], [order_no], [line], [kb_no] " +
                            " , [code_no], [part_no], [description], [qty], [ship_qty] " +
                            " , [asn_no], [rfid], [create_date] ) " +
                            " VALUES ( @barcode, @site, @supplier, @sort_name, @due " +
                            " , @invoice_no, @branch, @order_no, @line, @kb_no " +
                            " , @code_no, @part_no, @description, @qty, @ship_qty " +
                            " , @asn_no, @rfid, GETDATE() )";

                        using (SqlCommand command = connection.CreateCommand())
                        {
                            command.Connection = connection;
                            command.Transaction = transaction;
                            command.CommandText = insertQuery;

                            for (int i = 0; i < validRows.Count; i++)
                            {
                                currentRow = validRows[i];
                                command.Parameters.Clear();
                                command.Parameters.AddWithValue("@barcode", currentRow.Barcode);
                                command.Parameters.AddWithValue("@site", currentRow.Site);
                                command.Parameters.AddWithValue("@supplier", currentRow.Supplier);
                                command.Parameters.AddWithValue("@sort_name", currentRow.SortName);
                                command.Parameters.AddWithValue("@due", currentRow.Due);
                                command.Parameters.AddWithValue("@invoice_no", currentRow.InvoiceNo);
                                command.Parameters.AddWithValue("@branch", currentRow.Branch);
                                command.Parameters.AddWithValue("@order_no", currentRow.OrderNo);
                                command.Parameters.AddWithValue("@line", currentRow.Line);
                                command.Parameters.AddWithValue("@kb_no", currentRow.KbNo);
                                command.Parameters.AddWithValue("@code_no", currentRow.CodeNo);
                                command.Parameters.AddWithValue("@part_no", currentRow.PartNo);
                                command.Parameters.AddWithValue("@description", currentRow.Description);
                                command.Parameters.AddWithValue("@qty", currentRow.Qty);
                                command.Parameters.AddWithValue("@ship_qty", currentRow.ShipQty);
                                command.Parameters.AddWithValue("@asn_no", currentRow.AsnNo);
                                command.Parameters.AddWithValue("@rfid", currentRow.Rfid);
                                command.ExecuteNonQuery();
                            }
                        }

                        transaction.Commit();
                    }
                    catch (SqlException sqlEx)
                    {
                        SafeRollback(transaction, writeLog);

                        if (IsTransientSqlException(sqlEx))
                        {
                            writeLog(string.Format("Transient SQL error on '{0}' (will retry): {1}", fileName, sqlEx.Message), true);
                            return FileProcessOutcome.RetryLater;
                        }

                        string errType = (sqlEx.Number == 2627 || sqlEx.Number == 2601)
                            ? "DUPLICATE_IN_DB"
                            : "SQL_ERROR";

                        List<ImportErrorItem> sqlErrors = new List<ImportErrorItem>
                        {
                            CreateRowError(
                                currentRow != null ? currentRow.RowNumber : 1,
                                errType,
                                errType == "DUPLICATE_IN_DB" ? "barcode" : null,
                                currentRow != null ? currentRow.Barcode : null,
                                currentRow != null ? currentRow.Barcode : null,
                                currentRow != null ? currentRow.InvoiceNo : null,
                                currentRow != null ? currentRow.OrderNo : null,
                                currentRow != null ? currentRow.Line : null,
                                "SQL Error (" + sqlEx.Number + "): " + sqlEx.Message,
                                currentRow != null ? currentRow.RawRow : null)
                        };

                        return MoveToErrorAndLogDb(
                            filePath,
                            fileName,
                            errorPath,
                            connectionString,
                            totalDataRows,
                            sqlErrors,
                            writeLog);
                    }
                    catch (Exception ex)
                    {
                        SafeRollback(transaction, writeLog);

                        List<ImportErrorItem> unexpectedErrors = new List<ImportErrorItem>
                        {
                            CreateRowError(
                                currentRow != null ? currentRow.RowNumber : 1,
                                "SQL_ERROR",
                                null,
                                null,
                                currentRow != null ? currentRow.Barcode : null,
                                currentRow != null ? currentRow.InvoiceNo : null,
                                currentRow != null ? currentRow.OrderNo : null,
                                currentRow != null ? currentRow.Line : null,
                                ex.Message,
                                currentRow != null ? currentRow.RawRow : null)
                        };

                        return MoveToErrorAndLogDb(
                            filePath,
                            fileName,
                            errorPath,
                            connectionString,
                            totalDataRows,
                            unexpectedErrors,
                            writeLog);
                    }
                }

                // Commit succeeded -> move file to Imported and record SUCCESS in Import_Log
                string movedImportedPath = filePath;
                try
                {
                    movedImportedPath = MoveFileSafely(filePath, importedPath);
                    writeLog(string.Format("Imported '{0}' ({1} rows) -> '{2}'", fileName, validRows.Count, movedImportedPath), false);
                }
                catch (Exception exMove)
                {
                    writeLog(string.Format("DB insert succeeded for '{0}' but move to '{1}' failed: {2}", filePath, importedPath, exMove.Message), true);
                }

                SaveImportLogToDb(connectionString, new ImportLogRecord
                {
                    FileName = fileName,
                    MovedFilePath = movedImportedPath,
                    Status = "SUCCESS",
                    TotalRows = totalDataRows,
                    ErrorRows = 0,
                    ErrorSummary = null
                }, writeLog);

                return FileProcessOutcome.Success;
            }
            catch (SqlException sqlEx)
            {
                if (IsTransientSqlException(sqlEx))
                {
                    writeLog(string.Format("Database unavailable while processing '{0}' (will retry): {1}", fileName, sqlEx.Message), true);
                    return FileProcessOutcome.RetryLater;
                }

                writeLog(string.Format("SQL error opening connection for '{0}': {1}", fileName, sqlEx.Message), true);
                return FileProcessOutcome.RetryLater;
            }
        }

        private static FileProcessOutcome MoveToErrorAndLogDb(
            string filePath,
            string fileName,
            string errorPath,
            string connectionString,
            int totalDataRows,
            List<ImportErrorItem> errors,
            Action<string, bool> writeLog)
        {
            string movedErrorPath = filePath;
            try
            {
                movedErrorPath = MoveFileSafely(filePath, errorPath);
            }
            catch (Exception exMove)
            {
                writeLog(string.Format("Failed to move error file '{0}' to '{1}': {2}", filePath, errorPath, exMove.Message), true);
            }

            string summary = BuildErrorSummary(errors);
            int distinctErrorRows = errors.Select(e => e.RowNumber).Distinct().Count();

            writeLog(string.Format(
                "Import FAILED for '{0}' (Total={1}, ErrorRows={2}) -> Moved to '{3}' | {4}",
                fileName, totalDataRows, distinctErrorRows, movedErrorPath, summary), true);

            SaveImportLogToDb(connectionString, new ImportLogRecord
            {
                FileName = fileName,
                MovedFilePath = movedErrorPath,
                Status = "FAILED",
                TotalRows = totalDataRows,
                ErrorRows = distinctErrorRows,
                ErrorSummary = summary,
                Errors = errors
            }, writeLog);

            return FileProcessOutcome.MovedToError;
        }

        public static string BuildErrorSummary(List<ImportErrorItem> errors)
        {
            if (errors == null || errors.Count == 0)
                return string.Empty;

            var grouped = errors
                .GroupBy(e => e.ErrorType)
                .Select(g => g.Key + ": " + g.Count());

            string summary = string.Join(", ", grouped);
            return summary.Length > 500 ? summary.Substring(0, 497) + "..." : summary;
        }

        public static void SaveImportLogToDb(string connectionString, ImportLogRecord record, Action<string, bool> writeLog)
        {
            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    using (SqlTransaction tx = conn.BeginTransaction("NHKImportLog"))
                    {
                        try
                        {
                            int logId;
                            using (SqlCommand cmd = conn.CreateCommand())
                            {
                                cmd.Transaction = tx;
                                cmd.CommandText =
                                    "INSERT INTO [dbo].[Import_Log] " +
                                    "([file_name], [moved_file_path], [status], [total_rows], [error_rows], [error_summary], [is_acknowledged], [create_date]) " +
                                    "OUTPUT INSERTED.[id] " +
                                    "VALUES (@file_name, @moved_file_path, @status, @total_rows, @error_rows, @error_summary, @is_acknowledged, GETDATE())";

                                cmd.Parameters.AddWithValue("@file_name", Truncate(record.FileName, 255) ?? string.Empty);
                                cmd.Parameters.AddWithValue("@moved_file_path", (object)Truncate(record.MovedFilePath, 500) ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@status", record.Status ?? "FAILED");
                                cmd.Parameters.AddWithValue("@total_rows", record.TotalRows);
                                cmd.Parameters.AddWithValue("@error_rows", record.ErrorRows);
                                cmd.Parameters.AddWithValue("@error_summary", (object)Truncate(record.ErrorSummary, 500) ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@is_acknowledged", string.Equals(record.Status, "SUCCESS", StringComparison.OrdinalIgnoreCase));

                                logId = Convert.ToInt32(cmd.ExecuteScalar());
                            }

                            if (record.Errors != null && record.Errors.Count > 0)
                            {
                                using (SqlCommand detailCmd = conn.CreateCommand())
                                {
                                    detailCmd.Transaction = tx;
                                    detailCmd.CommandText =
                                        "INSERT INTO [dbo].[Import_Error_Detail] " +
                                        "([import_log_id], [row_number], [error_type], [column_name], [invalid_value], [barcode], [invoice_no], [order_no], [line], [error_message], [raw_row], [create_date]) " +
                                        "VALUES (@import_log_id, @row_number, @error_type, @column_name, @invalid_value, @barcode, @invoice_no, @order_no, @line, @error_message, @raw_row, GETDATE())";

                                    foreach (ImportErrorItem err in record.Errors)
                                    {
                                        detailCmd.Parameters.Clear();
                                        detailCmd.Parameters.AddWithValue("@import_log_id", logId);
                                        detailCmd.Parameters.AddWithValue("@row_number", err.RowNumber);
                                        detailCmd.Parameters.AddWithValue("@error_type", Truncate(err.ErrorType, 50) ?? "UNKNOWN");
                                        detailCmd.Parameters.AddWithValue("@column_name", (object)Truncate(err.ColumnName, 100) ?? DBNull.Value);
                                        detailCmd.Parameters.AddWithValue("@invalid_value", (object)Truncate(err.InvalidValue, 500) ?? DBNull.Value);
                                        detailCmd.Parameters.AddWithValue("@barcode", (object)Truncate(err.Barcode, 100) ?? DBNull.Value);
                                        detailCmd.Parameters.AddWithValue("@invoice_no", (object)Truncate(err.InvoiceNo, 100) ?? DBNull.Value);
                                        detailCmd.Parameters.AddWithValue("@order_no", (object)Truncate(err.OrderNo, 100) ?? DBNull.Value);
                                        detailCmd.Parameters.AddWithValue("@line", (object)Truncate(err.Line, 50) ?? DBNull.Value);
                                        detailCmd.Parameters.AddWithValue("@error_message", Truncate(err.ErrorMessage, 1000) ?? string.Empty);
                                        detailCmd.Parameters.AddWithValue("@raw_row", (object)err.RawRow ?? DBNull.Value);
                                        detailCmd.ExecuteNonQuery();
                                    }
                                }
                            }

                            tx.Commit();
                        }
                        catch
                        {
                            SafeRollback(tx, writeLog);
                            throw;
                        }
                    }
                }
            }
            catch (SqlException sqlEx) when (sqlEx.Number == 208)
            {
                writeLog("DB Log warning: [Import_Log]/[Import_Error_Detail] table not found. Please run Database/01_Create_Import_Log_Tables.sql.", true);
            }
            catch (Exception ex)
            {
                writeLog("Failed to save Import_Log to database: " + ex.Message, true);
            }
        }

        private static void SafeRollback(SqlTransaction transaction, Action<string, bool> writeLog)
        {
            if (transaction == null)
                return;

            try
            {
                transaction.Rollback();
            }
            catch (Exception ex)
            {
                writeLog("SQL Rollback warning: " + ex.Message, true);
            }
        }

        private static ImportErrorItem CreateRowError(
            int rowNumber,
            string errorType,
            string columnName,
            string invalidValue,
            string barcode,
            string invoiceNo,
            string orderNo,
            string line,
            string message,
            string rawRow)
        {
            return new ImportErrorItem
            {
                RowNumber = rowNumber,
                ErrorType = errorType,
                ColumnName = columnName,
                InvalidValue = invalidValue,
                Barcode = barcode,
                InvoiceNo = invoiceNo,
                OrderNo = orderNo,
                Line = line,
                ErrorMessage = message,
                RawRow = rawRow
            };
        }

        private static bool IsValidDateValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            string trimmed = value.Trim();
            DateTime parsed;
            if (DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return true;
            if (DateTime.TryParse(trimmed, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsed))
                return true;

            string[] extraFormats = { "yyyyMMdd", "dd/MM/yyyy", "dd-MM-yyyy", "yyyy/MM/dd" };
            return DateTime.TryParseExact(trimmed, extraFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed);
        }

        private static bool IsValidNumericValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            decimal parsed;
            return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed);
        }

        private static string Truncate(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
