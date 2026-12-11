-- ============================================================================
-- NHKService Import Error Logging Tables
-- Database: NHK
-- Description:
--   1. [dbo].[Import_Log]          : File-level import history (Header)
--   2. [dbo].[Import_Error_Detail] : Row-level error details (Detail, 1:N)
-- ============================================================================

IF OBJECT_ID(N'[dbo].[Import_Log]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Import_Log] (
        [id]                INT IDENTITY(1,1) NOT NULL,
        [file_name]         NVARCHAR(255) NOT NULL,
        [moved_file_path]   NVARCHAR(500) NULL,
        [status]            VARCHAR(20)   NOT NULL,
        [total_rows]        INT           NOT NULL CONSTRAINT [DF_Import_Log_TotalRows] DEFAULT (0),
        [error_rows]        INT           NOT NULL CONSTRAINT [DF_Import_Log_ErrorRows] DEFAULT (0),
        [error_summary]     NVARCHAR(500) NULL,
        [is_acknowledged]   BIT           NOT NULL CONSTRAINT [DF_Import_Log_IsAck] DEFAULT (0),
        [acknowledged_by]   NVARCHAR(100) NULL,
        [acknowledged_date] DATETIME      NULL,
        [create_date]       DATETIME      NOT NULL CONSTRAINT [DF_Import_Log_CreateDate] DEFAULT (GETDATE()),
        CONSTRAINT [PK_Import_Log] PRIMARY KEY CLUSTERED ([id] ASC)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Import_Log_Status_Ack_Date'
      AND object_id = OBJECT_ID(N'[dbo].[Import_Log]')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Import_Log_Status_Ack_Date]
        ON [dbo].[Import_Log] ([status] ASC, [is_acknowledged] ASC, [create_date] DESC);
END
GO

IF OBJECT_ID(N'[dbo].[Import_Error_Detail]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Import_Error_Detail] (
        [id]            INT IDENTITY(1,1) NOT NULL,
        [import_log_id] INT            NOT NULL,
        [row_number]    INT            NOT NULL,
        [error_type]    VARCHAR(50)    NOT NULL,
        [column_name]   NVARCHAR(100)  NULL,
        [invalid_value] NVARCHAR(500)  NULL,
        [barcode]       NVARCHAR(100)  NULL,
        [invoice_no]    NVARCHAR(100)  NULL,
        [order_no]      NVARCHAR(100)  NULL,
        [line]          NVARCHAR(50)   NULL,
        [error_message] NVARCHAR(1000) NOT NULL,
        [raw_row]       NVARCHAR(MAX)  NULL,
        [create_date]   DATETIME       NOT NULL CONSTRAINT [DF_Import_Error_Detail_CreateDate] DEFAULT (GETDATE()),
        CONSTRAINT [PK_Import_Error_Detail] PRIMARY KEY CLUSTERED ([id] ASC),
        CONSTRAINT [FK_Import_Error_Detail_Import_Log]
            FOREIGN KEY ([import_log_id]) REFERENCES [dbo].[Import_Log] ([id]) ON DELETE CASCADE
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Import_Error_Detail_LogId_Row'
      AND object_id = OBJECT_ID(N'[dbo].[Import_Error_Detail]')
)
BEGIN
    CREATE NONCLUSTERED INDEX [IX_Import_Error_Detail_LogId_Row]
        ON [dbo].[Import_Error_Detail] ([import_log_id] ASC, [row_number] ASC);
END
GO
