using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Persistence.Persistence.Migrations;

[DbContext(typeof(StoreDbContext))]
[Migration("20261225103000_StoreControls")]
public sealed class StoreControls : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE dbo.StoreSettings(
                Id int PRIMARY KEY CHECK(Id=1),ShopName nvarchar(80) NOT NULL,
                TaxRate decimal(5,2) NOT NULL CHECK(TaxRate BETWEEN 0 AND 100));
            CREATE TABLE Security.EmployeeRestrictions(
                UserId bigint REFERENCES Security.Users(Id) NOT NULL,
                Operation nvarchar(24) NOT NULL, PRIMARY KEY(UserId,Operation));
            DECLARE @profile nvarchar(max)=(SELECT TOP (1) NewValuesJson FROM Audit.AuditEntries
                WHERE EntityName='StoreControl' AND Action='Profile' ORDER BY Id DESC);
            INSERT dbo.StoreSettings VALUES(1,COALESCE(JSON_VALUE(@profile,'$.Name'),N''),COALESCE(JSON_VALUE(@profile,'$.Rate'),'0'));
            WITH latest AS (
                SELECT EntityId,NewValuesJson,ROW_NUMBER() OVER(PARTITION BY EntityId ORDER BY Id DESC) AS n
                FROM Audit.AuditEntries WHERE EntityName='StoreControl' AND Action='Rules')
            INSERT Security.EmployeeRestrictions
                SELECT DISTINCT CONVERT(bigint,EntityId),j.value FROM latest
                CROSS APPLY OPENJSON(NewValuesJson,'$.Blocked') j WHERE n=1;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The journal remains intact for older releases.
        migrationBuilder.Sql("DROP TABLE Security.EmployeeRestrictions, dbo.StoreSettings;");
    }
}
