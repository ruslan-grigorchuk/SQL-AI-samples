// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace Mssql.McpServer;

public partial class ReadOnlyTools
{
    // SQL keywords that are not allowed in read-only mode
    private static readonly string[] ForbiddenKeywords = {
        "INSERT", "UPDATE", "DELETE", "DROP", "CREATE", "ALTER", "TRUNCATE",
        "INTO", "MERGE", "BULK", "EXEC", "EXECUTE", "SP_", "XP_", 
        "OPENROWSET", "OPENDATASOURCE", "OPENQUERY", "OPENXML",
        "BACKUP", "RESTORE", "DBCC", "SHUTDOWN", "RECONFIGURE",
        "GRANT", "REVOKE", "DENY", "KILL", "WAITFOR"
    };

    [McpServerTool(
        Title = "Read Data",
        ReadOnly = true,
        Idempotent = true,
        Destructive = false),
        Description("Executes SQL queries against SQL Database to read data")]
    public async Task<DbOperationResult> ReadData(
        [Description("SQL query to execute")] string sql)
    {
        // Validate SQL query for forbidden keywords
        var validationError = ValidateReadOnlyQuery(sql);
        if (validationError != null)
        {
            return new DbOperationResult(success: false, error: validationError);
        }

        try
        {
            using var conn = await _connectionFactory.GetOpenConnectionAsync();
            using var transaction = conn.BeginTransaction(IsolationLevel.ReadUncommitted);
            
            try
            {
                using var cmd = new SqlCommand(sql, conn, transaction);
                using var reader = await cmd.ExecuteReaderAsync();
                var results = new List<Dictionary<string, object?>>();
                
                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object?>();
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    }
                    results.Add(row);
                }
                
                // Close reader before rollback to avoid connection issues
                reader.Close();
                
                // ALWAYS ROLLBACK - never commit any changes
                transaction.Rollback();
                return new DbOperationResult(success: true, data: results);
            }
            catch (Exception)
            {
                try
                {
                    transaction.Rollback();
                }
                catch
                {
                    // Ignore rollback errors if transaction is already disposed
                }
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ReadData failed: {Message}", ex.Message);
            return new DbOperationResult(success: false, error: ex.Message);
        }
    }

    private static string? ValidateReadOnlyQuery(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return "SQL query cannot be empty";
        }

        // Remove comments and normalize whitespace for analysis
        var normalizedSql = RemoveSqlComments(sql);
        
        // Check for forbidden keywords using word boundaries to avoid false positives
        foreach (var keyword in ForbiddenKeywords)
        {
            var pattern = $@"\b{Regex.Escape(keyword)}\b";
            if (Regex.IsMatch(normalizedSql, pattern, RegexOptions.IgnoreCase))
            {
                return $"Forbidden keyword '{keyword}' detected. Only SELECT queries are allowed in read-only mode.";
            }
        }

        return null; // Valid
    }

    private static string RemoveSqlComments(string sql)
    {
        // Remove single-line comments (--) 
        sql = Regex.Replace(sql, @"--.*$", "", RegexOptions.Multiline);
        
        // Remove multi-line comments (/* */)
        sql = Regex.Replace(sql, @"/\*.*?\*/", "", RegexOptions.Singleline);
        
        // Normalize whitespace
        sql = Regex.Replace(sql, @"\s+", " ");
        
        return sql;
    }
}