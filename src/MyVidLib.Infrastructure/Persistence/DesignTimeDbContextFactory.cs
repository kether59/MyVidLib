// Copyright (c) 2026 MyVidLib. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root.

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Sqlite;

namespace MyVidLib.Infrastructure.Persistence;

/// <summary>
/// Factory pour créer le DbContext au moment du design (migrations EF Core).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MyVidLibDbContext>
{
    public MyVidLibDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<MyVidLibDbContext>();
        // Use a temporary file for design-time operations
        var databasePath = Path.Combine(Path.GetTempPath(), "MyVidLib_DesignTime.db");
        var connectionString = $"Data Source={databasePath}";
        optionsBuilder.UseSqlite(connectionString);
        return new MyVidLibDbContext(optionsBuilder.Options);
    }
}