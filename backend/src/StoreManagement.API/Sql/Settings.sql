IF OBJECT_ID('dbo.WebSettings','U') IS NULL
BEGIN
    CREATE TABLE dbo.WebSettings(Id int PRIMARY KEY CHECK(Id=1),ShopName nvarchar(80) NOT NULL,TaxRate decimal(5,2) NOT NULL CHECK(TaxRate BETWEEN 0 AND 100));
    CREATE TABLE dbo.WebEmployeeRestrictions(Employee nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
        Operation nvarchar(24) NOT NULL,PRIMARY KEY(Employee,Operation));
    INSERT dbo.WebSettings SELECT 1,COALESCE(JSON_VALUE(ControlJson,'$.Profile.Name'),N''),
        COALESCE(JSON_VALUE(ControlJson,'$.Profile.Rate'),'0') FROM dbo.WebStore WHERE Id=1;
    INSERT dbo.WebEmployeeRestrictions
        SELECT JSON_VALUE(r.value,'$.Employee'),a.value FROM dbo.WebStore
        CROSS APPLY OPENJSON(ControlJson,'$.Rules') r CROSS APPLY OPENJSON(r.value,'$.Blocked') a WHERE Id=1;
    UPDATE dbo.WebStore SET ControlJson=JSON_MODIFY(JSON_MODIFY(ControlJson,'$.Rules',NULL),'$.Profile',NULL) WHERE Id=1 AND ControlJson IS NOT NULL;
END;
