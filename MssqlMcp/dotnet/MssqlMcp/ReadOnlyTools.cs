// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace Mssql.McpServer;

/// <summary>
/// Contains only read-only database tools for use in READONLY mode
/// This is a separate partial class that only includes ReadOnly=true methods
/// </summary>
[McpServerToolType]
public partial class ReadOnlyTools(ISqlConnectionFactory connectionFactory, ILogger<ReadOnlyTools> logger)
{
    private readonly ISqlConnectionFactory _connectionFactory = connectionFactory;
    private readonly ILogger<ReadOnlyTools> _logger = logger;
}