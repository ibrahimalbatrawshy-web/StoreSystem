/*
 StoreManagement Full-System Test Dataset (Staging)
 Generated from the supplied StoreManagement Database Schema & Test Data Guide.
 All data is fictional. Run ONLY on a development/test database.
 Creates isolated TestData tables; does not modify Catalog/Sales/Inventory/etc.
 Business keys in this script are not identity IDs.
*/
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET XACT_ABORT ON;
GO
IF SCHEMA_ID(N'TestData') IS NULL EXEC(N'CREATE SCHEMA TestData');
GO

IF OBJECT_ID(N'TestData.Categories', N'U') IS NOT NULL DROP TABLE TestData.Categories;
GO
CREATE TABLE TestData.Categories
(
    [Code] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Categories ([Code], [NameAr]) VALUES

(N'CAT001', N'بقالة'),
(N'CAT002', N'زيوت وسمن'),
(N'CAT003', N'أرز ومكرونة وحبوب'),
(N'CAT004', N'ألبان وجبن'),
(N'CAT005', N'مشروبات وعصائر'),
(N'CAT006', N'سناكس وحلويات'),
(N'CAT007', N'منظفات'),
(N'CAT008', N'عناية شخصية'),
(N'CAT009', N'معلبات وصلصات'),
(N'CAT010', N'توابل'),
(N'CAT011', N'ورقيات'),
(N'CAT012', N'مستلزمات منزلية'),
(N'CAT013', N'منتجات أطفال'),
(N'CAT014', N'مخبوزات'),
(N'CAT015', N'مجمدات');
GO

IF OBJECT_ID(N'TestData.Brands', N'U') IS NOT NULL DROP TABLE TestData.Brands;
GO
CREATE TABLE TestData.Brands
(
    [BrandName] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Brands ([BrandName]) VALUES

(N'عام'),
(N'جهينة'),
(N'دومتي'),
(N'عبور لاند'),
(N'كريستال'),
(N'الضحى'),
(N'الملكة'),
(N'العروسة'),
(N'نسكافيه'),
(N'شيبسي'),
(N'تايد'),
(N'فيري'),
(N'فاين'),
(N'هاينز'),
(N'أبو عوف'),
(N'بيتي');
GO

IF OBJECT_ID(N'TestData.Units', N'U') IS NOT NULL DROP TABLE TestData.Units;
GO
CREATE TABLE TestData.Units
(
    [Code] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [UnitKindName] NVARCHAR(MAX) NULL,
    [DecimalPlaces] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Units ([Code], [NameAr], [UnitKindName], [DecimalPlaces]) VALUES

(N'PCS', N'قطعة', N'Count', N'0'),
(N'KG', N'كيلوجرام', N'Mass', N'3'),
(N'BOX', N'علبة', N'Package', N'0');
GO

IF OBJECT_ID(N'TestData.Warehouses', N'U') IS NOT NULL DROP TABLE TestData.Warehouses;
GO
CREATE TABLE TestData.Warehouses
(
    [Code] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [IsDefault] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Warehouses ([Code], [NameAr], [IsDefault]) VALUES

(N'WH-MAIN', N'المخزن الرئيسي', N'1'),
(N'WH-SEC', N'مخزن إضافي', N'0');
GO

IF OBJECT_ID(N'TestData.PriceTypes', N'U') IS NOT NULL DROP TABLE TestData.PriceTypes;
GO
CREATE TABLE TestData.PriceTypes
(
    [Code] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [PriceRole] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.PriceTypes ([Code], [NameAr], [PriceRole]) VALUES

(N'RETAIL', N'قطاعي', N'1'),
(N'WHOLESALE', N'جملة', N'2'),
(N'PURCHASE', N'شراء', N'6');
GO

IF OBJECT_ID(N'TestData.PaymentMethods', N'U') IS NOT NULL DROP TABLE TestData.PaymentMethods;
GO
CREATE TABLE TestData.PaymentMethods
(
    [Code] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [MethodType] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.PaymentMethods ([Code], [NameAr], [MethodType]) VALUES

(N'CASH', N'نقدي', N'1'),
(N'CARD', N'بطاقة', N'2'),
(N'WALLET', N'محفظة إلكترونية', N'5'),
(N'CREDIT', N'آجل', N'4');
GO

IF OBJECT_ID(N'TestData.Products', N'U') IS NOT NULL DROP TABLE TestData.Products;
GO
CREATE TABLE TestData.Products
(
    [SKU] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [CategoryCode] NVARCHAR(MAX) NULL,
    [BrandName] NVARCHAR(MAX) NULL,
    [BaseUnitCode] NVARCHAR(MAX) NULL,
    [PackDescription] NVARCHAR(MAX) NULL,
    [PurchasePriceEGP] NVARCHAR(MAX) NULL,
    [RetailPriceEGP] NVARCHAR(MAX) NULL,
    [WholesalePriceEGP] NVARCHAR(MAX) NULL,
    [ReorderLevel] NVARCHAR(MAX) NULL,
    [IsWeighted] NVARCHAR(MAX) NULL,
    [IsActive] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Products ([SKU], [NameAr], [CategoryCode], [BrandName], [BaseUnitCode], [PackDescription], [PurchasePriceEGP], [RetailPriceEGP], [WholesalePriceEGP], [ReorderLevel], [IsWeighted], [IsActive]) VALUES

(N'EG-0001', N'أرز مصري سايب', N'CAT003', N'الضحى', N'KG', N'كيلوجرام', N'38.51', N'45.61', N'41.96', N'5', N'1', N'1'),
(N'EG-0002', N'مكرونة كرتونة 12 قطعة', N'CAT003', N'الملكة', N'PCS', N'كرتونة 12 قطعة', N'11.61', N'15.48', N'14.24', N'10', N'0', N'1'),
(N'EG-0003', N'زيت عباد الشمس قطعة', N'CAT002', N'كريستال', N'PCS', N'قطعة', N'72.62', N'84.37', N'77.62', N'5', N'0', N'1'),
(N'EG-0004', N'سكر أبيض سايب', N'CAT001', N'عام', N'KG', N'كيلوجرام', N'27.54', N'32.46', N'29.86', N'10', N'1', N'1'),
(N'EG-0005', N'لبن كامل الدسم عبوة 2 لتر', N'CAT004', N'جهينة', N'PCS', N'عبوة 2 لتر', N'33.35', N'40.88', N'37.61', N'20', N'0', N'1'),
(N'EG-0006', N'جبنة بيضاء سايب', N'CAT004', N'دومتي', N'KG', N'كيلوجرام', N'100.08', N'119.66', N'110.09', N'15', N'1', N'1'),
(N'EG-0007', N'مياه معدنية عبوة 500 جم', N'CAT005', N'عام', N'PCS', N'عبوة 500 جم', N'5.14', N'8.22', N'7.56', N'5', N'0', N'1'),
(N'EG-0008', N'عصير مانجو عبوة 2 لتر', N'CAT005', N'جهينة', N'PCS', N'عبوة 2 لتر', N'9.88', N'14.27', N'13.13', N'5', N'0', N'1'),
(N'EG-0009', N'شيبسي عبوة 1 كجم', N'CAT006', N'شيبسي', N'PCS', N'عبوة 1 كجم', N'8.2', N'11.71', N'10.77', N'20', N'0', N'1'),
(N'EG-0010', N'بسكويت ويفر عبوة 1 كجم', N'CAT006', N'عام', N'PCS', N'عبوة 1 كجم', N'4.15', N'6.23', N'5.73', N'15', N'0', N'1'),
(N'EG-0011', N'مسحوق غسيل عبوة 250 جم', N'CAT007', N'تايد', N'PCS', N'عبوة 250 جم', N'75.37', N'89.44', N'82.28', N'5', N'0', N'1'),
(N'EG-0012', N'سائل أطباق عبوة 500 جم', N'CAT007', N'فيري', N'PCS', N'عبوة 500 جم', N'28.5', N'35.62', N'32.77', N'10', N'0', N'1'),
(N'EG-0013', N'شامبو عبوة 500 جم', N'CAT008', N'عام', N'PCS', N'عبوة 500 جم', N'38.67', N'50.64', N'46.59', N'15', N'0', N'1'),
(N'EG-0014', N'صلصة طماطم كرتونة 12 قطعة', N'CAT009', N'هاينز', N'PCS', N'كرتونة 12 قطعة', N'20.64', N'27.51', N'25.31', N'20', N'0', N'1'),
(N'EG-0015', N'كمون عبوة 2 لتر', N'CAT010', N'أبو عوف', N'PCS', N'عبوة 2 لتر', N'13.34', N'18.9', N'17.39', N'20', N'0', N'1'),
(N'EG-0016', N'مناديل وجه عبوة 2 لتر', N'CAT011', N'فاين', N'PCS', N'عبوة 2 لتر', N'16.58', N'22.11', N'20.34', N'20', N'0', N'1'),
(N'EG-0017', N'أكياس قمامة عبوة 1 لتر', N'CAT012', N'عام', N'PCS', N'عبوة 1 لتر', N'9.08', N'12.71', N'11.69', N'20', N'0', N'1'),
(N'EG-0018', N'حفاضات أطفال قطعة', N'CAT013', N'عام', N'BOX', N'قطعة', N'119.35', N'144.26', N'132.72', N'20', N'0', N'1'),
(N'EG-0019', N'عيش توست عبوة 500 جم', N'CAT014', N'عام', N'PCS', N'عبوة 500 جم', N'23.28', N'29.63', N'27.26', N'5', N'0', N'1'),
(N'EG-0020', N'خضار مجمد عبوة 2 لتر', N'CAT015', N'عام', N'PCS', N'عبوة 2 لتر', N'32.91', N'41.37', N'38.06', N'5', N'0', N'1'),
(N'EG-0021', N'أرز مصري سايب', N'CAT003', N'الضحى', N'KG', N'كيلوجرام', N'40.76', N'48.27', N'44.41', N'15', N'1', N'1'),
(N'EG-0022', N'مكرونة قطعة', N'CAT003', N'الملكة', N'PCS', N'قطعة', N'12.69', N'16.92', N'15.57', N'20', N'0', N'1'),
(N'EG-0023', N'زيت عباد الشمس عبوة 250 جم', N'CAT002', N'كريستال', N'PCS', N'عبوة 250 جم', N'69.53', N'80.77', N'74.31', N'20', N'0', N'1'),
(N'EG-0024', N'سكر أبيض سايب', N'CAT001', N'عام', N'KG', N'كيلوجرام', N'27.35', N'32.23', N'29.65', N'5', N'1', N'1'),
(N'EG-0025', N'لبن كامل الدسم عبوة 1 كجم', N'CAT004', N'جهينة', N'PCS', N'عبوة 1 كجم', N'30.01', N'36.79', N'33.85', N'10', N'0', N'1'),
(N'EG-0026', N'جبنة بيضاء سايب', N'CAT004', N'دومتي', N'KG', N'كيلوجرام', N'102.67', N'122.76', N'112.94', N'15', N'1', N'1'),
(N'EG-0027', N'مياه معدنية عبوة 2 لتر', N'CAT005', N'عام', N'PCS', N'عبوة 2 لتر', N'5.27', N'8.44', N'7.76', N'10', N'0', N'1'),
(N'EG-0028', N'عصير مانجو عبوة 500 جم', N'CAT005', N'جهينة', N'PCS', N'عبوة 500 جم', N'10.6', N'15.31', N'14.09', N'10', N'0', N'1'),
(N'EG-0029', N'شيبسي عبوة 2 لتر', N'CAT006', N'شيبسي', N'PCS', N'عبوة 2 لتر', N'7.46', N'10.65', N'9.8', N'10', N'0', N'1'),
(N'EG-0030', N'بسكويت ويفر عبوة 1 لتر', N'CAT006', N'عام', N'PCS', N'عبوة 1 لتر', N'3.86', N'5.8', N'5.34', N'20', N'0', N'1'),
(N'EG-0031', N'مسحوق غسيل عبوة 500 جم', N'CAT007', N'تايد', N'PCS', N'عبوة 500 جم', N'76.03', N'90.22', N'83.0', N'20', N'0', N'1'),
(N'EG-0032', N'سائل أطباق كرتونة 12 قطعة', N'CAT007', N'فيري', N'PCS', N'كرتونة 12 قطعة', N'31.05', N'38.81', N'35.71', N'20', N'0', N'1'),
(N'EG-0033', N'شامبو عبوة 1 كجم', N'CAT008', N'عام', N'PCS', N'عبوة 1 كجم', N'46.05', N'60.3', N'55.48', N'5', N'0', N'1'),
(N'EG-0034', N'صلصة طماطم عبوة 1 لتر', N'CAT009', N'هاينز', N'PCS', N'عبوة 1 لتر', N'20.05', N'26.74', N'24.6', N'5', N'0', N'1'),
(N'EG-0035', N'كمون قطعة', N'CAT010', N'أبو عوف', N'PCS', N'قطعة', N'12.43', N'17.61', N'16.2', N'10', N'0', N'1'),
(N'EG-0036', N'مناديل وجه كرتونة 12 قطعة', N'CAT011', N'فاين', N'PCS', N'كرتونة 12 قطعة', N'14.98', N'19.97', N'18.37', N'10', N'0', N'1'),
(N'EG-0037', N'أكياس قمامة عبوة 1 لتر', N'CAT012', N'عام', N'PCS', N'عبوة 1 لتر', N'9.46', N'13.25', N'12.19', N'5', N'0', N'1'),
(N'EG-0038', N'حفاضات أطفال عبوة 500 جم', N'CAT013', N'عام', N'BOX', N'عبوة 500 جم', N'131.64', N'159.11', N'146.38', N'15', N'0', N'1'),
(N'EG-0039', N'عيش توست كرتونة 12 قطعة', N'CAT014', N'عام', N'PCS', N'كرتونة 12 قطعة', N'23.21', N'29.54', N'27.18', N'5', N'0', N'1'),
(N'EG-0040', N'خضار مجمد قطعة', N'CAT015', N'عام', N'PCS', N'قطعة', N'31.2', N'39.23', N'36.09', N'20', N'0', N'1'),
(N'EG-0041', N'أرز مصري سايب', N'CAT003', N'الضحى', N'KG', N'كيلوجرام', N'44.49', N'52.68', N'48.47', N'5', N'1', N'1'),
(N'EG-0042', N'مكرونة عبوة 2 لتر', N'CAT003', N'الملكة', N'PCS', N'عبوة 2 لتر', N'10.78', N'14.37', N'13.22', N'15', N'0', N'1'),
(N'EG-0043', N'زيت عباد الشمس عبوة 500 جم', N'CAT002', N'كريستال', N'PCS', N'عبوة 500 جم', N'72.63', N'84.38', N'77.63', N'10', N'0', N'1'),
(N'EG-0044', N'سكر أبيض سايب', N'CAT001', N'عام', N'KG', N'كيلوجرام', N'25.96', N'30.6', N'28.15', N'20', N'1', N'1'),
(N'EG-0045', N'لبن كامل الدسم عبوة 1 لتر', N'CAT004', N'جهينة', N'PCS', N'عبوة 1 لتر', N'29.72', N'36.43', N'33.52', N'15', N'0', N'1'),
(N'EG-0046', N'جبنة بيضاء سايب', N'CAT004', N'دومتي', N'KG', N'كيلوجرام', N'81.77', N'97.76', N'89.94', N'15', N'1', N'1'),
(N'EG-0047', N'مياه معدنية كرتونة 12 قطعة', N'CAT005', N'عام', N'PCS', N'كرتونة 12 قطعة', N'5.19', N'8.31', N'7.65', N'15', N'0', N'1'),
(N'EG-0048', N'عصير مانجو عبوة 250 جم', N'CAT005', N'جهينة', N'PCS', N'عبوة 250 جم', N'9.39', N'13.56', N'12.48', N'20', N'0', N'1'),
(N'EG-0049', N'شيبسي عبوة 1 كجم', N'CAT006', N'شيبسي', N'PCS', N'عبوة 1 كجم', N'7.79', N'11.13', N'10.24', N'5', N'0', N'1'),
(N'EG-0050', N'بسكويت ويفر كرتونة 12 قطعة', N'CAT006', N'عام', N'PCS', N'كرتونة 12 قطعة', N'4.43', N'6.65', N'6.12', N'15', N'0', N'1'),
(N'EG-0051', N'مسحوق غسيل عبوة 250 جم', N'CAT007', N'تايد', N'PCS', N'عبوة 250 جم', N'73.95', N'87.75', N'80.73', N'20', N'0', N'1'),
(N'EG-0052', N'سائل أطباق عبوة 1 لتر', N'CAT007', N'فيري', N'PCS', N'عبوة 1 لتر', N'25.97', N'32.46', N'29.86', N'15', N'0', N'1'),
(N'EG-0053', N'شامبو كرتونة 12 قطعة', N'CAT008', N'عام', N'PCS', N'كرتونة 12 قطعة', N'37.97', N'49.73', N'45.75', N'10', N'0', N'1'),
(N'EG-0054', N'صلصة طماطم قطعة', N'CAT009', N'هاينز', N'PCS', N'قطعة', N'19.09', N'25.45', N'23.41', N'5', N'0', N'1'),
(N'EG-0055', N'كمون عبوة 1 كجم', N'CAT010', N'أبو عوف', N'PCS', N'عبوة 1 كجم', N'12.49', N'17.69', N'16.27', N'5', N'0', N'1'),
(N'EG-0056', N'مناديل وجه عبوة 1 لتر', N'CAT011', N'فاين', N'PCS', N'عبوة 1 لتر', N'16.03', N'21.37', N'19.66', N'20', N'0', N'1'),
(N'EG-0057', N'أكياس قمامة كرتونة 12 قطعة', N'CAT012', N'عام', N'PCS', N'كرتونة 12 قطعة', N'11.01', N'15.42', N'14.19', N'10', N'0', N'1'),
(N'EG-0058', N'حفاضات أطفال عبوة 1 لتر', N'CAT013', N'عام', N'BOX', N'عبوة 1 لتر', N'107.57', N'130.02', N'119.62', N'15', N'0', N'1'),
(N'EG-0059', N'عيش توست عبوة 2 لتر', N'CAT014', N'عام', N'PCS', N'عبوة 2 لتر', N'25.79', N'32.82', N'30.19', N'10', N'0', N'1'),
(N'EG-0060', N'خضار مجمد عبوة 1 كجم', N'CAT015', N'عام', N'PCS', N'عبوة 1 كجم', N'40.28', N'50.64', N'46.59', N'20', N'0', N'1'),
(N'EG-0061', N'أرز مصري سايب', N'CAT003', N'الضحى', N'KG', N'كيلوجرام', N'35.64', N'42.21', N'38.83', N'15', N'1', N'1'),
(N'EG-0062', N'مكرونة عبوة 2 لتر', N'CAT003', N'الملكة', N'PCS', N'عبوة 2 لتر', N'11.15', N'14.87', N'13.68', N'10', N'0', N'1'),
(N'EG-0063', N'زيت عباد الشمس عبوة 1 كجم', N'CAT002', N'كريستال', N'PCS', N'عبوة 1 كجم', N'77.61', N'90.16', N'82.95', N'10', N'0', N'1'),
(N'EG-0064', N'سكر أبيض سايب', N'CAT001', N'عام', N'KG', N'كيلوجرام', N'31.8', N'37.48', N'34.48', N'15', N'1', N'1'),
(N'EG-0065', N'لبن كامل الدسم عبوة 1 لتر', N'CAT004', N'جهينة', N'PCS', N'عبوة 1 لتر', N'31.25', N'38.31', N'35.25', N'10', N'0', N'1'),
(N'EG-0066', N'جبنة بيضاء سايب', N'CAT004', N'دومتي', N'KG', N'كيلوجرام', N'105.94', N'126.67', N'116.54', N'10', N'1', N'1'),
(N'EG-0067', N'مياه معدنية قطعة', N'CAT005', N'عام', N'PCS', N'قطعة', N'5.02', N'8.03', N'7.39', N'10', N'0', N'1'),
(N'EG-0068', N'عصير مانجو عبوة 500 جم', N'CAT005', N'جهينة', N'PCS', N'عبوة 500 جم', N'8.03', N'11.6', N'10.67', N'15', N'0', N'1'),
(N'EG-0069', N'شيبسي عبوة 1 لتر', N'CAT006', N'شيبسي', N'PCS', N'عبوة 1 لتر', N'6.86', N'9.8', N'9.02', N'20', N'0', N'1'),
(N'EG-0070', N'بسكويت ويفر عبوة 500 جم', N'CAT006', N'عام', N'PCS', N'عبوة 500 جم', N'3.58', N'5.38', N'4.95', N'20', N'0', N'1'),
(N'EG-0071', N'مسحوق غسيل قطعة', N'CAT007', N'تايد', N'PCS', N'قطعة', N'66.94', N'79.43', N'73.08', N'5', N'0', N'1'),
(N'EG-0072', N'سائل أطباق قطعة', N'CAT007', N'فيري', N'PCS', N'قطعة', N'28.68', N'35.84', N'32.97', N'10', N'0', N'1'),
(N'EG-0073', N'شامبو قطعة', N'CAT008', N'عام', N'PCS', N'قطعة', N'46.21', N'60.51', N'55.67', N'5', N'0', N'1'),
(N'EG-0074', N'صلصة طماطم عبوة 1 لتر', N'CAT009', N'هاينز', N'PCS', N'عبوة 1 لتر', N'16.18', N'21.58', N'19.85', N'20', N'0', N'1'),
(N'EG-0075', N'كمون عبوة 1 لتر', N'CAT010', N'أبو عوف', N'PCS', N'عبوة 1 لتر', N'12.13', N'17.18', N'15.81', N'10', N'0', N'1'),
(N'EG-0076', N'مناديل وجه قطعة', N'CAT011', N'فاين', N'PCS', N'قطعة', N'13.75', N'18.33', N'16.86', N'5', N'0', N'1'),
(N'EG-0077', N'أكياس قمامة قطعة', N'CAT012', N'عام', N'PCS', N'قطعة', N'9.26', N'12.96', N'11.92', N'20', N'0', N'1'),
(N'EG-0078', N'حفاضات أطفال قطعة', N'CAT013', N'عام', N'BOX', N'قطعة', N'129.11', N'156.05', N'143.57', N'10', N'0', N'1'),
(N'EG-0079', N'عيش توست عبوة 250 جم', N'CAT014', N'عام', N'PCS', N'عبوة 250 جم', N'23.92', N'30.44', N'28.0', N'20', N'0', N'1'),
(N'EG-0080', N'خضار مجمد قطعة', N'CAT015', N'عام', N'PCS', N'قطعة', N'38.57', N'48.49', N'44.61', N'15', N'0', N'1'),
(N'EG-0081', N'أرز مصري سايب', N'CAT003', N'الضحى', N'KG', N'كيلوجرام', N'43.55', N'51.57', N'47.44', N'20', N'1', N'1'),
(N'EG-0082', N'مكرونة عبوة 2 لتر', N'CAT003', N'الملكة', N'PCS', N'عبوة 2 لتر', N'13.22', N'17.63', N'16.22', N'10', N'0', N'1'),
(N'EG-0083', N'زيت عباد الشمس كرتونة 12 قطعة', N'CAT002', N'كريستال', N'PCS', N'كرتونة 12 قطعة', N'72.67', N'84.43', N'77.68', N'20', N'0', N'1'),
(N'EG-0084', N'سكر أبيض سايب', N'CAT001', N'عام', N'KG', N'كيلوجرام', N'28.53', N'33.62', N'30.93', N'20', N'1', N'1'),
(N'EG-0085', N'لبن كامل الدسم عبوة 1 لتر', N'CAT004', N'جهينة', N'PCS', N'عبوة 1 لتر', N'33.92', N'41.58', N'38.25', N'15', N'0', N'1'),
(N'EG-0086', N'جبنة بيضاء سايب', N'CAT004', N'دومتي', N'KG', N'كيلوجرام', N'82.09', N'98.15', N'90.3', N'10', N'1', N'1'),
(N'EG-0087', N'مياه معدنية عبوة 500 جم', N'CAT005', N'عام', N'PCS', N'عبوة 500 جم', N'4.86', N'7.77', N'7.15', N'20', N'0', N'1'),
(N'EG-0088', N'عصير مانجو عبوة 250 جم', N'CAT005', N'جهينة', N'PCS', N'عبوة 250 جم', N'9.48', N'13.69', N'12.59', N'10', N'0', N'1'),
(N'EG-0089', N'شيبسي عبوة 250 جم', N'CAT006', N'شيبسي', N'PCS', N'عبوة 250 جم', N'7.79', N'11.13', N'10.24', N'5', N'0', N'1'),
(N'EG-0090', N'بسكويت ويفر عبوة 1 لتر', N'CAT006', N'عام', N'PCS', N'عبوة 1 لتر', N'4.28', N'6.42', N'5.91', N'10', N'0', N'1'),
(N'EG-0091', N'مسحوق غسيل عبوة 500 جم', N'CAT007', N'تايد', N'PCS', N'عبوة 500 جم', N'82.47', N'97.87', N'90.04', N'15', N'0', N'1'),
(N'EG-0092', N'سائل أطباق عبوة 1 لتر', N'CAT007', N'فيري', N'PCS', N'عبوة 1 لتر', N'27.2', N'34.0', N'31.28', N'10', N'0', N'1'),
(N'EG-0093', N'شامبو قطعة', N'CAT008', N'عام', N'PCS', N'قطعة', N'40.65', N'53.23', N'48.97', N'15', N'0', N'1'),
(N'EG-0094', N'صلصة طماطم عبوة 1 لتر', N'CAT009', N'هاينز', N'PCS', N'عبوة 1 لتر', N'19.1', N'25.47', N'23.43', N'5', N'0', N'1'),
(N'EG-0095', N'كمون عبوة 1 كجم', N'CAT010', N'أبو عوف', N'PCS', N'عبوة 1 كجم', N'10.72', N'15.18', N'13.97', N'5', N'0', N'1'),
(N'EG-0096', N'مناديل وجه عبوة 1 كجم', N'CAT011', N'فاين', N'PCS', N'عبوة 1 كجم', N'16.43', N'21.91', N'20.16', N'20', N'0', N'1'),
(N'EG-0097', N'أكياس قمامة عبوة 1 لتر', N'CAT012', N'عام', N'PCS', N'عبوة 1 لتر', N'11.35', N'15.89', N'14.62', N'5', N'0', N'1'),
(N'EG-0098', N'حفاضات أطفال عبوة 1 لتر', N'CAT013', N'عام', N'BOX', N'عبوة 1 لتر', N'102.19', N'123.52', N'113.64', N'5', N'0', N'1'),
(N'EG-0099', N'عيش توست عبوة 2 لتر', N'CAT014', N'عام', N'PCS', N'عبوة 2 لتر', N'20.74', N'26.39', N'24.28', N'10', N'0', N'1'),
(N'EG-0100', N'خضار مجمد كرتونة 12 قطعة', N'CAT015', N'عام', N'PCS', N'كرتونة 12 قطعة', N'40.62', N'51.07', N'46.98', N'15', N'0', N'1');
GO

IF OBJECT_ID(N'TestData.ProductBarcodes', N'U') IS NOT NULL DROP TABLE TestData.ProductBarcodes;
GO
CREATE TABLE TestData.ProductBarcodes
(
    [SKU] NVARCHAR(MAX) NULL,
    [Barcode] NVARCHAR(MAX) NULL,
    [BarcodeType] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.ProductBarcodes ([SKU], [Barcode], [BarcodeType]) VALUES

(N'EG-0001', N'7219111788803', N'1'),
(N'EG-0002', N'8954855727891', N'1'),
(N'EG-0003', N'5627902618000', N'1'),
(N'EG-0004', N'9898702585656', N'1'),
(N'EG-0005', N'7547411818785', N'1'),
(N'EG-0006', N'8553304737766', N'1'),
(N'EG-0007', N'1730047145899', N'1'),
(N'EG-0008', N'1732437886955', N'1'),
(N'EG-0009', N'0754791264201', N'1'),
(N'EG-0010', N'7229704832653', N'1'),
(N'EG-0011', N'8161898988510', N'1'),
(N'EG-0012', N'0896698800332', N'1'),
(N'EG-0013', N'4404757348037', N'1'),
(N'EG-0014', N'9641939263404', N'1'),
(N'EG-0015', N'7461294548853', N'1'),
(N'EG-0016', N'1023990023070', N'1'),
(N'EG-0017', N'0949804382847', N'1'),
(N'EG-0018', N'5443821758470', N'1'),
(N'EG-0019', N'3757393574607', N'1'),
(N'EG-0020', N'3604538051991', N'1'),
(N'EG-0021', N'3340430030183', N'1'),
(N'EG-0022', N'1798962758365', N'1'),
(N'EG-0023', N'1558738599437', N'1'),
(N'EG-0024', N'6795579844523', N'1'),
(N'EG-0025', N'8828573005800', N'1'),
(N'EG-0026', N'9709442837083', N'1'),
(N'EG-0027', N'9189059404913', N'1'),
(N'EG-0028', N'6988891763409', N'1'),
(N'EG-0029', N'8053428601009', N'1'),
(N'EG-0030', N'5974784648688', N'1'),
(N'EG-0031', N'2307467508222', N'1'),
(N'EG-0032', N'2193092189765', N'1'),
(N'EG-0033', N'0003081831235', N'1'),
(N'EG-0034', N'0117413349289', N'1'),
(N'EG-0035', N'9926376532185', N'1'),
(N'EG-0036', N'1228715846266', N'1'),
(N'EG-0037', N'1935349084352', N'1'),
(N'EG-0038', N'9498697258278', N'1'),
(N'EG-0039', N'2766519701354', N'1'),
(N'EG-0040', N'7613900301233', N'1'),
(N'EG-0041', N'2793601185341', N'1'),
(N'EG-0042', N'1275595432539', N'1'),
(N'EG-0043', N'1261177761371', N'1'),
(N'EG-0044', N'9524858775893', N'1'),
(N'EG-0045', N'7492513489770', N'1'),
(N'EG-0046', N'3405379333310', N'1'),
(N'EG-0047', N'0170475011693', N'1'),
(N'EG-0048', N'3912963962011', N'1'),
(N'EG-0049', N'1180373016125', N'1'),
(N'EG-0050', N'6387074699533', N'1'),
(N'EG-0051', N'9136728409274', N'1'),
(N'EG-0052', N'0581283273751', N'1'),
(N'EG-0053', N'3826768380720', N'1'),
(N'EG-0054', N'5046049600486', N'1'),
(N'EG-0055', N'5517953243316', N'1'),
(N'EG-0056', N'5391623099386', N'1'),
(N'EG-0057', N'6533885837804', N'1'),
(N'EG-0058', N'6095466221636', N'1'),
(N'EG-0059', N'0582669321905', N'1'),
(N'EG-0060', N'3973314454913', N'1'),
(N'EG-0061', N'2561359043868', N'1'),
(N'EG-0062', N'7378704857545', N'1'),
(N'EG-0063', N'1872695793678', N'1'),
(N'EG-0064', N'4989498803484', N'1'),
(N'EG-0065', N'5953429639274', N'1'),
(N'EG-0066', N'0522652485795', N'1'),
(N'EG-0067', N'2374381099631', N'1'),
(N'EG-0068', N'2884315269981', N'1'),
(N'EG-0069', N'9374596447848', N'1'),
(N'EG-0070', N'7321805775256', N'1'),
(N'EG-0071', N'7526710014395', N'1'),
(N'EG-0072', N'3283444001971', N'1'),
(N'EG-0073', N'3492635172011', N'1'),
(N'EG-0074', N'3907369336771', N'1'),
(N'EG-0075', N'1282301361557', N'1'),
(N'EG-0076', N'8457939551066', N'1'),
(N'EG-0077', N'7384582858505', N'1'),
(N'EG-0078', N'6035413991328', N'1'),
(N'EG-0079', N'0014682822799', N'1'),
(N'EG-0080', N'2692096681874', N'1'),
(N'EG-0081', N'6203505659030', N'1'),
(N'EG-0082', N'9857585551615', N'1'),
(N'EG-0083', N'7757145928623', N'1'),
(N'EG-0084', N'9928966659340', N'1'),
(N'EG-0085', N'2743816109557', N'1'),
(N'EG-0086', N'2055744022090', N'1'),
(N'EG-0087', N'0072893003673', N'1'),
(N'EG-0088', N'3892732303019', N'1'),
(N'EG-0089', N'3272196664244', N'1'),
(N'EG-0090', N'1371015305329', N'1'),
(N'EG-0091', N'1960024616986', N'1'),
(N'EG-0092', N'7541676709925', N'1'),
(N'EG-0093', N'0796587585022', N'1'),
(N'EG-0094', N'1372715684813', N'1'),
(N'EG-0095', N'4503692452264', N'1'),
(N'EG-0096', N'2481763132067', N'1'),
(N'EG-0097', N'6775091003363', N'1'),
(N'EG-0098', N'4213575814767', N'1'),
(N'EG-0099', N'1520770239848', N'1'),
(N'EG-0100', N'5954194536225', N'1');
GO

IF OBJECT_ID(N'TestData.Suppliers', N'U') IS NOT NULL DROP TABLE TestData.Suppliers;
GO
CREATE TABLE TestData.Suppliers
(
    [SupplierCode] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [SupplierType] NVARCHAR(MAX) NULL,
    [PaymentTermDays] NVARCHAR(MAX) NULL,
    [CreditLimitEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Suppliers ([SupplierCode], [NameAr], [SupplierType], [PaymentTermDays], [CreditLimitEGP]) VALUES

(N'SUP001', N'مؤسسة النور للتجارة', N'تاجر جملة', N'30', N'50000'),
(N'SUP002', N'شركة الأمان للتوزيع', N'موزع', N'15', N'75000'),
(N'SUP003', N'مخازن القاهرة للمواد الغذائية', N'تاجر جملة', N'10', N'30000'),
(N'SUP004', N'شركة الإمداد للمنظفات', N'موزع', N'21', N'40000'),
(N'SUP005', N'مصنع المنتجات الغذائية', N'مصنع', N'30', N'100000'),
(N'SUP006', N'مؤسسة الخير للتوريدات', N'تاجر جملة', N'7', N'25000');
GO

IF OBJECT_ID(N'TestData.SupplierProducts', N'U') IS NOT NULL DROP TABLE TestData.SupplierProducts;
GO
CREATE TABLE TestData.SupplierProducts
(
    [SupplierCode] NVARCHAR(MAX) NULL,
    [SKU] NVARCHAR(MAX) NULL,
    [LastPurchaseCostEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.SupplierProducts ([SupplierCode], [SKU], [LastPurchaseCostEGP]) VALUES

(N'SUP001', N'EG-0001', N'38.51'),
(N'SUP002', N'EG-0002', N'11.61'),
(N'SUP003', N'EG-0003', N'72.62'),
(N'SUP004', N'EG-0004', N'27.54'),
(N'SUP005', N'EG-0005', N'33.35'),
(N'SUP006', N'EG-0006', N'100.08'),
(N'SUP001', N'EG-0007', N'5.14'),
(N'SUP002', N'EG-0008', N'9.88'),
(N'SUP003', N'EG-0009', N'8.2'),
(N'SUP004', N'EG-0010', N'4.15'),
(N'SUP005', N'EG-0011', N'75.37'),
(N'SUP006', N'EG-0012', N'28.5'),
(N'SUP001', N'EG-0013', N'38.67'),
(N'SUP002', N'EG-0014', N'20.64'),
(N'SUP003', N'EG-0015', N'13.34'),
(N'SUP004', N'EG-0016', N'16.58'),
(N'SUP005', N'EG-0017', N'9.08'),
(N'SUP006', N'EG-0018', N'119.35'),
(N'SUP001', N'EG-0019', N'23.28'),
(N'SUP002', N'EG-0020', N'32.91'),
(N'SUP003', N'EG-0021', N'40.76'),
(N'SUP004', N'EG-0022', N'12.69'),
(N'SUP005', N'EG-0023', N'69.53'),
(N'SUP006', N'EG-0024', N'27.35'),
(N'SUP001', N'EG-0025', N'30.01'),
(N'SUP002', N'EG-0026', N'102.67'),
(N'SUP003', N'EG-0027', N'5.27'),
(N'SUP004', N'EG-0028', N'10.6'),
(N'SUP005', N'EG-0029', N'7.46'),
(N'SUP006', N'EG-0030', N'3.86'),
(N'SUP001', N'EG-0031', N'76.03'),
(N'SUP002', N'EG-0032', N'31.05'),
(N'SUP003', N'EG-0033', N'46.05'),
(N'SUP004', N'EG-0034', N'20.05'),
(N'SUP005', N'EG-0035', N'12.43'),
(N'SUP006', N'EG-0036', N'14.98'),
(N'SUP001', N'EG-0037', N'9.46'),
(N'SUP002', N'EG-0038', N'131.64'),
(N'SUP003', N'EG-0039', N'23.21'),
(N'SUP004', N'EG-0040', N'31.2'),
(N'SUP005', N'EG-0041', N'44.49'),
(N'SUP006', N'EG-0042', N'10.78'),
(N'SUP001', N'EG-0043', N'72.63'),
(N'SUP002', N'EG-0044', N'25.96'),
(N'SUP003', N'EG-0045', N'29.72'),
(N'SUP004', N'EG-0046', N'81.77'),
(N'SUP005', N'EG-0047', N'5.19'),
(N'SUP006', N'EG-0048', N'9.39'),
(N'SUP001', N'EG-0049', N'7.79'),
(N'SUP002', N'EG-0050', N'4.43'),
(N'SUP003', N'EG-0051', N'73.95'),
(N'SUP004', N'EG-0052', N'25.97'),
(N'SUP005', N'EG-0053', N'37.97'),
(N'SUP006', N'EG-0054', N'19.09'),
(N'SUP001', N'EG-0055', N'12.49'),
(N'SUP002', N'EG-0056', N'16.03'),
(N'SUP003', N'EG-0057', N'11.01'),
(N'SUP004', N'EG-0058', N'107.57'),
(N'SUP005', N'EG-0059', N'25.79'),
(N'SUP006', N'EG-0060', N'40.28'),
(N'SUP001', N'EG-0061', N'35.64'),
(N'SUP002', N'EG-0062', N'11.15'),
(N'SUP003', N'EG-0063', N'77.61'),
(N'SUP004', N'EG-0064', N'31.8'),
(N'SUP005', N'EG-0065', N'31.25'),
(N'SUP006', N'EG-0066', N'105.94'),
(N'SUP001', N'EG-0067', N'5.02'),
(N'SUP002', N'EG-0068', N'8.03'),
(N'SUP003', N'EG-0069', N'6.86'),
(N'SUP004', N'EG-0070', N'3.58'),
(N'SUP005', N'EG-0071', N'66.94'),
(N'SUP006', N'EG-0072', N'28.68'),
(N'SUP001', N'EG-0073', N'46.21'),
(N'SUP002', N'EG-0074', N'16.18'),
(N'SUP003', N'EG-0075', N'12.13'),
(N'SUP004', N'EG-0076', N'13.75'),
(N'SUP005', N'EG-0077', N'9.26'),
(N'SUP006', N'EG-0078', N'129.11'),
(N'SUP001', N'EG-0079', N'23.92'),
(N'SUP002', N'EG-0080', N'38.57'),
(N'SUP003', N'EG-0081', N'43.55'),
(N'SUP004', N'EG-0082', N'13.22'),
(N'SUP005', N'EG-0083', N'72.67'),
(N'SUP006', N'EG-0084', N'28.53'),
(N'SUP001', N'EG-0085', N'33.92'),
(N'SUP002', N'EG-0086', N'82.09'),
(N'SUP003', N'EG-0087', N'4.86'),
(N'SUP004', N'EG-0088', N'9.48'),
(N'SUP005', N'EG-0089', N'7.79'),
(N'SUP006', N'EG-0090', N'4.28'),
(N'SUP001', N'EG-0091', N'82.47'),
(N'SUP002', N'EG-0092', N'27.2'),
(N'SUP003', N'EG-0093', N'40.65'),
(N'SUP004', N'EG-0094', N'19.1'),
(N'SUP005', N'EG-0095', N'10.72'),
(N'SUP006', N'EG-0096', N'16.43'),
(N'SUP001', N'EG-0097', N'11.35'),
(N'SUP002', N'EG-0098', N'102.19'),
(N'SUP003', N'EG-0099', N'20.74'),
(N'SUP004', N'EG-0100', N'40.62');
GO

IF OBJECT_ID(N'TestData.Customers', N'U') IS NOT NULL DROP TABLE TestData.Customers;
GO
CREATE TABLE TestData.Customers
(
    [CustomerCode] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL,
    [CustomerType] NVARCHAR(MAX) NULL,
    [CreditTermsCode] NVARCHAR(MAX) NULL,
    [DueDays] NVARCHAR(MAX) NULL,
    [CreditLimitEGP] NVARCHAR(MAX) NULL,
    [IsWalkIn] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Customers ([CustomerCode], [NameAr], [CustomerType], [CreditTermsCode], [DueDays], [CreditLimitEGP], [IsWalkIn]) VALUES

(N'CUS-WALK', N'عميل نقدي', N'RETAIL', N'CASH', N'0', N'0', N'1'),
(N'CUS001', N'سوبر ماركت الأمل', N'WHOLESALE', N'NET30', N'30', N'10000', N'0'),
(N'CUS002', N'كشك المحطة', N'RETAIL', N'MONTHLY', N'30', N'5000', N'0'),
(N'CUS003', N'ميني ماركت السلام', N'WHOLESALE', N'NET15', N'15', N'15000', N'0'),
(N'CUS004', N'عميل تجزئة أحمد', N'RETAIL', N'CASH', N'0', N'0', N'0'),
(N'CUS005', N'بقالة الحي', N'WHOLESALE', N'NET30', N'30', N'20000', N'0'),
(N'CUS006', N'كشك النيل', N'RETAIL', N'MONTHLY', N'30', N'6000', N'0');
GO

IF OBJECT_ID(N'TestData.OpeningStock', N'U') IS NOT NULL DROP TABLE TestData.OpeningStock;
GO
CREATE TABLE TestData.OpeningStock
(
    [WarehouseCode] NVARCHAR(MAX) NULL,
    [SKU] NVARCHAR(MAX) NULL,
    [QuantityBase] NVARCHAR(MAX) NULL,
    [AverageCostBaseEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.OpeningStock ([WarehouseCode], [SKU], [QuantityBase], [AverageCostBaseEGP]) VALUES

(N'WH-MAIN', N'EG-0001', N'96.254', N'38.51'),
(N'WH-MAIN', N'EG-0002', N'82.666', N'11.61'),
(N'WH-MAIN', N'EG-0003', N'19.78', N'72.62'),
(N'WH-MAIN', N'EG-0004', N'104.151', N'27.54'),
(N'WH-MAIN', N'EG-0005', N'36.092', N'33.35'),
(N'WH-MAIN', N'EG-0006', N'92.171', N'100.08'),
(N'WH-MAIN', N'EG-0007', N'89.432', N'5.14'),
(N'WH-MAIN', N'EG-0008', N'45.206', N'9.88'),
(N'WH-MAIN', N'EG-0009', N'103.653', N'8.2'),
(N'WH-MAIN', N'EG-0010', N'72.792', N'4.15'),
(N'WH-MAIN', N'EG-0011', N'18.31', N'75.37'),
(N'WH-MAIN', N'EG-0012', N'106.309', N'28.5'),
(N'WH-MAIN', N'EG-0013', N'73.247', N'38.67'),
(N'WH-MAIN', N'EG-0014', N'87.34', N'20.64'),
(N'WH-MAIN', N'EG-0015', N'92.986', N'13.34'),
(N'WH-MAIN', N'EG-0016', N'97.22', N'16.58'),
(N'WH-MAIN', N'EG-0017', N'87.048', N'9.08'),
(N'WH-MAIN', N'EG-0018', N'56.648', N'119.35'),
(N'WH-MAIN', N'EG-0019', N'104.922', N'23.28'),
(N'WH-MAIN', N'EG-0020', N'79.596', N'32.91'),
(N'WH-MAIN', N'EG-0021', N'107.722', N'40.76'),
(N'WH-MAIN', N'EG-0022', N'74.193', N'12.69'),
(N'WH-MAIN', N'EG-0023', N'32.001', N'69.53'),
(N'WH-MAIN', N'EG-0024', N'21.283', N'27.35'),
(N'WH-MAIN', N'EG-0025', N'45.186', N'30.01'),
(N'WH-MAIN', N'EG-0026', N'112.697', N'102.67'),
(N'WH-MAIN', N'EG-0027', N'87.509', N'5.27'),
(N'WH-MAIN', N'EG-0028', N'30.601', N'10.6'),
(N'WH-MAIN', N'EG-0029', N'106.116', N'7.46'),
(N'WH-MAIN', N'EG-0030', N'92.029', N'3.86'),
(N'WH-MAIN', N'EG-0031', N'98.235', N'76.03'),
(N'WH-MAIN', N'EG-0032', N'68.627', N'31.05'),
(N'WH-MAIN', N'EG-0033', N'80.073', N'46.05'),
(N'WH-MAIN', N'EG-0034', N'111.686', N'20.05'),
(N'WH-MAIN', N'EG-0035', N'111.521', N'12.43'),
(N'WH-MAIN', N'EG-0036', N'90.183', N'14.98'),
(N'WH-MAIN', N'EG-0037', N'26.029', N'9.46'),
(N'WH-MAIN', N'EG-0038', N'58.718', N'131.64'),
(N'WH-MAIN', N'EG-0039', N'35.053', N'23.21'),
(N'WH-MAIN', N'EG-0040', N'21.343', N'31.2'),
(N'WH-MAIN', N'EG-0041', N'30.285', N'44.49'),
(N'WH-MAIN', N'EG-0042', N'118.813', N'10.78'),
(N'WH-MAIN', N'EG-0043', N'95.904', N'72.63'),
(N'WH-MAIN', N'EG-0044', N'84.987', N'25.96'),
(N'WH-MAIN', N'EG-0045', N'64.191', N'29.72'),
(N'WH-MAIN', N'EG-0046', N'61.072', N'81.77'),
(N'WH-MAIN', N'EG-0047', N'78.129', N'5.19'),
(N'WH-MAIN', N'EG-0048', N'16.383', N'9.39'),
(N'WH-MAIN', N'EG-0049', N'18.155', N'7.79'),
(N'WH-MAIN', N'EG-0050', N'114.102', N'4.43'),
(N'WH-MAIN', N'EG-0051', N'62.911', N'73.95'),
(N'WH-MAIN', N'EG-0052', N'53.451', N'25.97'),
(N'WH-MAIN', N'EG-0053', N'93.813', N'37.97'),
(N'WH-MAIN', N'EG-0054', N'63.74', N'19.09'),
(N'WH-MAIN', N'EG-0055', N'42.245', N'12.49'),
(N'WH-MAIN', N'EG-0056', N'111.125', N'16.03'),
(N'WH-MAIN', N'EG-0057', N'32.49', N'11.01'),
(N'WH-MAIN', N'EG-0058', N'91.573', N'107.57'),
(N'WH-MAIN', N'EG-0059', N'42.111', N'25.79'),
(N'WH-MAIN', N'EG-0060', N'114.231', N'40.28'),
(N'WH-MAIN', N'EG-0061', N'20.915', N'35.64'),
(N'WH-MAIN', N'EG-0062', N'19.461', N'11.15'),
(N'WH-MAIN', N'EG-0063', N'115.716', N'77.61'),
(N'WH-MAIN', N'EG-0064', N'55.029', N'31.8'),
(N'WH-MAIN', N'EG-0065', N'35.31', N'31.25'),
(N'WH-MAIN', N'EG-0066', N'46.17', N'105.94'),
(N'WH-MAIN', N'EG-0067', N'95.912', N'5.02'),
(N'WH-MAIN', N'EG-0068', N'70.516', N'8.03'),
(N'WH-MAIN', N'EG-0069', N'98.421', N'6.86'),
(N'WH-MAIN', N'EG-0070', N'114.057', N'3.58'),
(N'WH-MAIN', N'EG-0071', N'69.435', N'66.94'),
(N'WH-MAIN', N'EG-0072', N'102.525', N'28.68'),
(N'WH-MAIN', N'EG-0073', N'39.828', N'46.21'),
(N'WH-MAIN', N'EG-0074', N'18.841', N'16.18'),
(N'WH-MAIN', N'EG-0075', N'93.04', N'12.13'),
(N'WH-MAIN', N'EG-0076', N'45.585', N'13.75'),
(N'WH-MAIN', N'EG-0077', N'40.609', N'9.26'),
(N'WH-MAIN', N'EG-0078', N'90.575', N'129.11'),
(N'WH-MAIN', N'EG-0079', N'116.904', N'23.92'),
(N'WH-MAIN', N'EG-0080', N'73.565', N'38.57'),
(N'WH-MAIN', N'EG-0081', N'84.023', N'43.55'),
(N'WH-MAIN', N'EG-0082', N'69.123', N'13.22'),
(N'WH-MAIN', N'EG-0083', N'37.495', N'72.67'),
(N'WH-MAIN', N'EG-0084', N'93.464', N'28.53'),
(N'WH-MAIN', N'EG-0085', N'61.486', N'33.92'),
(N'WH-MAIN', N'EG-0086', N'49.436', N'82.09'),
(N'WH-MAIN', N'EG-0087', N'116.872', N'4.86'),
(N'WH-MAIN', N'EG-0088', N'45.093', N'9.48'),
(N'WH-MAIN', N'EG-0089', N'30.68', N'7.79'),
(N'WH-MAIN', N'EG-0090', N'78.181', N'4.28'),
(N'WH-MAIN', N'EG-0091', N'100.43', N'82.47'),
(N'WH-MAIN', N'EG-0092', N'94.306', N'27.2'),
(N'WH-MAIN', N'EG-0093', N'73.966', N'40.65'),
(N'WH-MAIN', N'EG-0094', N'86.919', N'19.1'),
(N'WH-MAIN', N'EG-0095', N'24.221', N'10.72'),
(N'WH-MAIN', N'EG-0096', N'108.014', N'16.43'),
(N'WH-MAIN', N'EG-0097', N'114.231', N'11.35'),
(N'WH-MAIN', N'EG-0098', N'110.818', N'102.19'),
(N'WH-MAIN', N'EG-0099', N'36.933', N'20.74'),
(N'WH-MAIN', N'EG-0100', N'81.352', N'40.62');
GO

IF OBJECT_ID(N'TestData.PurchaseInvoices', N'U') IS NOT NULL DROP TABLE TestData.PurchaseInvoices;
GO
CREATE TABLE TestData.PurchaseInvoices
(
    [InvoiceNumber] NVARCHAR(MAX) NULL,
    [SupplierCode] NVARCHAR(MAX) NULL,
    [WarehouseCode] NVARCHAR(MAX) NULL,
    [InvoiceDate] NVARCHAR(MAX) NULL,
    [DueDate] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL,
    [SubtotalEGP] NVARCHAR(MAX) NULL,
    [DiscountTotalEGP] NVARCHAR(MAX) NULL,
    [TaxTotalEGP] NVARCHAR(MAX) NULL,
    [GrandTotalEGP] NVARCHAR(MAX) NULL,
    [PaidTotalEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.PurchaseInvoices ([InvoiceNumber], [SupplierCode], [WarehouseCode], [InvoiceDate], [DueDate], [Status], [SubtotalEGP], [DiscountTotalEGP], [TaxTotalEGP], [GrandTotalEGP], [PaidTotalEGP]) VALUES

(N'PINV-2026-0001', N'SUP001', N'WH-MAIN', N'2026-10-06T00:00:00', N'2026-11-05T00:00:00', N'2', N'11153.96', N'0', N'0', N'11153.96', N'11153.96'),
(N'PINV-2026-0002', N'SUP002', N'WH-MAIN', N'2026-10-11T00:00:00', N'2026-11-10T00:00:00', N'2', N'10151.32', N'0', N'0', N'10151.32', N'10151.32'),
(N'PINV-2026-0003', N'SUP003', N'WH-MAIN', N'2026-10-16T00:00:00', N'2026-11-15T00:00:00', N'2', N'7180.05', N'0', N'0', N'7180.05', N'2872.02'),
(N'PINV-2026-0004', N'SUP004', N'WH-MAIN', N'2026-10-21T00:00:00', N'2026-11-20T00:00:00', N'2', N'5418.84', N'0', N'0', N'5418.84', N'5418.84'),
(N'PINV-2026-0005', N'SUP005', N'WH-MAIN', N'2026-10-26T00:00:00', N'2026-11-25T00:00:00', N'2', N'11019.75', N'0', N'0', N'11019.75', N'11019.75'),
(N'PINV-2026-0006', N'SUP006', N'WH-MAIN', N'2026-10-31T00:00:00', N'2026-11-30T00:00:00', N'2', N'4215.42', N'0', N'0', N'4215.42', N'1686.17'),
(N'PINV-2026-0007', N'SUP001', N'WH-MAIN', N'2026-11-05T00:00:00', N'2026-12-05T00:00:00', N'2', N'9149.25', N'0', N'0', N'9149.25', N'9149.25'),
(N'PINV-2026-0008', N'SUP002', N'WH-MAIN', N'2026-11-10T00:00:00', N'2026-12-10T00:00:00', N'2', N'11040.85', N'0', N'0', N'11040.85', N'11040.85');
GO

IF OBJECT_ID(N'TestData.PurchaseInvoiceLines', N'U') IS NOT NULL DROP TABLE TestData.PurchaseInvoiceLines;
GO
CREATE TABLE TestData.PurchaseInvoiceLines
(
    [LineKey] NVARCHAR(MAX) NULL,
    [InvoiceNumber] NVARCHAR(MAX) NULL,
    [SKU] NVARCHAR(MAX) NULL,
    [Quantity] NVARCHAR(MAX) NULL,
    [UnitCostEGP] NVARCHAR(MAX) NULL,
    [GrossAmountEGP] NVARCHAR(MAX) NULL,
    [DiscountEGP] NVARCHAR(MAX) NULL,
    [TaxEGP] NVARCHAR(MAX) NULL,
    [LineTotalEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.PurchaseInvoiceLines ([LineKey], [InvoiceNumber], [SKU], [Quantity], [UnitCostEGP], [GrossAmountEGP], [DiscountEGP], [TaxEGP], [LineTotalEGP]) VALUES

(N'PINV-2026-0001-L01', N'PINV-2026-0001', N'EG-0006', N'48', N'100.08', N'4803.84', N'0', N'0', N'4803.84'),
(N'PINV-2026-0001-L02', N'PINV-2026-0001', N'EG-0053', N'26', N'37.97', N'987.22', N'0', N'0', N'987.22'),
(N'PINV-2026-0001-L03', N'PINV-2026-0001', N'EG-0010', N'14', N'4.15', N'58.1', N'0', N'0', N'58.1'),
(N'PINV-2026-0001-L04', N'PINV-2026-0001', N'EG-0028', N'38', N'10.6', N'402.8', N'0', N'0', N'402.8'),
(N'PINV-2026-0001-L05', N'PINV-2026-0001', N'EG-0086', N'12', N'82.09', N'985.08', N'0', N'0', N'985.08'),
(N'PINV-2026-0001-L06', N'PINV-2026-0001', N'EG-0095', N'45', N'10.72', N'482.4', N'0', N'0', N'482.4'),
(N'PINV-2026-0001-L07', N'PINV-2026-0001', N'EG-0002', N'33', N'11.61', N'383.13', N'0', N'0', N'383.13'),
(N'PINV-2026-0001-L08', N'PINV-2026-0001', N'EG-0091', N'37', N'82.47', N'3051.39', N'0', N'0', N'3051.39'),
(N'PINV-2026-0002-L01', N'PINV-2026-0002', N'EG-0098', N'42', N'102.19', N'4291.98', N'0', N'0', N'4291.98'),
(N'PINV-2026-0002-L02', N'PINV-2026-0002', N'EG-0075', N'15', N'12.13', N'181.95', N'0', N'0', N'181.95'),
(N'PINV-2026-0002-L03', N'PINV-2026-0002', N'EG-0073', N'43', N'46.21', N'1987.03', N'0', N'0', N'1987.03'),
(N'PINV-2026-0002-L04', N'PINV-2026-0002', N'EG-0052', N'48', N'25.97', N'1246.56', N'0', N'0', N'1246.56'),
(N'PINV-2026-0002-L05', N'PINV-2026-0002', N'EG-0012', N'27', N'28.5', N'769.5', N'0', N'0', N'769.5'),
(N'PINV-2026-0002-L06', N'PINV-2026-0002', N'EG-0080', N'25', N'38.57', N'964.25', N'0', N'0', N'964.25'),
(N'PINV-2026-0002-L07', N'PINV-2026-0002', N'EG-0013', N'10', N'38.67', N'386.7', N'0', N'0', N'386.7'),
(N'PINV-2026-0002-L08', N'PINV-2026-0002', N'EG-0062', N'29', N'11.15', N'323.35', N'0', N'0', N'323.35'),
(N'PINV-2026-0003-L01', N'PINV-2026-0003', N'EG-0097', N'30', N'11.35', N'340.5', N'0', N'0', N'340.5'),
(N'PINV-2026-0003-L02', N'PINV-2026-0003', N'EG-0061', N'45', N'35.64', N'1603.8', N'0', N'0', N'1603.8'),
(N'PINV-2026-0003-L03', N'PINV-2026-0003', N'EG-0002', N'22', N'11.61', N'255.42', N'0', N'0', N'255.42'),
(N'PINV-2026-0003-L04', N'PINV-2026-0003', N'EG-0085', N'38', N'33.92', N'1288.96', N'0', N'0', N'1288.96'),
(N'PINV-2026-0003-L05', N'PINV-2026-0003', N'EG-0003', N'41', N'72.62', N'2977.42', N'0', N'0', N'2977.42'),
(N'PINV-2026-0003-L06', N'PINV-2026-0003', N'EG-0007', N'11', N'5.14', N'56.54', N'0', N'0', N'56.54'),
(N'PINV-2026-0003-L07', N'PINV-2026-0003', N'EG-0029', N'49', N'7.46', N'365.54', N'0', N'0', N'365.54'),
(N'PINV-2026-0003-L08', N'PINV-2026-0003', N'EG-0022', N'23', N'12.69', N'291.87', N'0', N'0', N'291.87'),
(N'PINV-2026-0004-L01', N'PINV-2026-0004', N'EG-0052', N'43', N'25.97', N'1116.71', N'0', N'0', N'1116.71'),
(N'PINV-2026-0004-L02', N'PINV-2026-0004', N'EG-0030', N'30', N'3.86', N'115.8', N'0', N'0', N'115.8'),
(N'PINV-2026-0004-L03', N'PINV-2026-0004', N'EG-0060', N'23', N'40.28', N'926.44', N'0', N'0', N'926.44'),
(N'PINV-2026-0004-L04', N'PINV-2026-0004', N'EG-0039', N'21', N'23.21', N'487.41', N'0', N'0', N'487.41'),
(N'PINV-2026-0004-L05', N'PINV-2026-0004', N'EG-0091', N'10', N'82.47', N'824.7', N'0', N'0', N'824.7'),
(N'PINV-2026-0004-L06', N'PINV-2026-0004', N'EG-0002', N'17', N'11.61', N'197.37', N'0', N'0', N'197.37'),
(N'PINV-2026-0004-L07', N'PINV-2026-0004', N'EG-0085', N'49', N'33.92', N'1662.08', N'0', N'0', N'1662.08'),
(N'PINV-2026-0004-L08', N'PINV-2026-0004', N'EG-0068', N'11', N'8.03', N'88.33', N'0', N'0', N'88.33'),
(N'PINV-2026-0005-L01', N'PINV-2026-0005', N'EG-0040', N'36', N'31.2', N'1123.2', N'0', N'0', N'1123.2'),
(N'PINV-2026-0005-L02', N'PINV-2026-0005', N'EG-0025', N'44', N'30.01', N'1320.44', N'0', N'0', N'1320.44'),
(N'PINV-2026-0005-L03', N'PINV-2026-0005', N'EG-0052', N'44', N'25.97', N'1142.68', N'0', N'0', N'1142.68'),
(N'PINV-2026-0005-L04', N'PINV-2026-0005', N'EG-0019', N'34', N'23.28', N'791.52', N'0', N'0', N'791.52'),
(N'PINV-2026-0005-L05', N'PINV-2026-0005', N'EG-0091', N'44', N'82.47', N'3628.68', N'0', N'0', N'3628.68'),
(N'PINV-2026-0005-L06', N'PINV-2026-0005', N'EG-0092', N'23', N'27.2', N'625.6', N'0', N'0', N'625.6'),
(N'PINV-2026-0005-L07', N'PINV-2026-0005', N'EG-0086', N'27', N'82.09', N'2216.43', N'0', N'0', N'2216.43'),
(N'PINV-2026-0005-L08', N'PINV-2026-0005', N'EG-0090', N'40', N'4.28', N'171.2', N'0', N'0', N'171.2'),
(N'PINV-2026-0006-L01', N'PINV-2026-0006', N'EG-0030', N'49', N'3.86', N'189.14', N'0', N'0', N'189.14'),
(N'PINV-2026-0006-L02', N'PINV-2026-0006', N'EG-0010', N'17', N'4.15', N'70.55', N'0', N'0', N'70.55'),
(N'PINV-2026-0006-L03', N'PINV-2026-0006', N'EG-0008', N'23', N'9.88', N'227.24', N'0', N'0', N'227.24'),
(N'PINV-2026-0006-L04', N'PINV-2026-0006', N'EG-0068', N'13', N'8.03', N'104.39', N'0', N'0', N'104.39'),
(N'PINV-2026-0006-L05', N'PINV-2026-0006', N'EG-0031', N'10', N'76.03', N'760.3', N'0', N'0', N'760.3'),
(N'PINV-2026-0006-L06', N'PINV-2026-0006', N'EG-0083', N'15', N'72.67', N'1090.05', N'0', N'0', N'1090.05'),
(N'PINV-2026-0006-L07', N'PINV-2026-0006', N'EG-0051', N'18', N'73.95', N'1331.1', N'0', N'0', N'1331.1'),
(N'PINV-2026-0006-L08', N'PINV-2026-0006', N'EG-0097', N'39', N'11.35', N'442.65', N'0', N'0', N'442.65'),
(N'PINV-2026-0007-L01', N'PINV-2026-0007', N'EG-0064', N'38', N'31.8', N'1208.4', N'0', N'0', N'1208.4'),
(N'PINV-2026-0007-L02', N'PINV-2026-0007', N'EG-0040', N'43', N'31.2', N'1341.6', N'0', N'0', N'1341.6'),
(N'PINV-2026-0007-L03', N'PINV-2026-0007', N'EG-0046', N'33', N'81.77', N'2698.41', N'0', N'0', N'2698.41'),
(N'PINV-2026-0007-L04', N'PINV-2026-0007', N'EG-0048', N'50', N'9.39', N'469.5', N'0', N'0', N'469.5'),
(N'PINV-2026-0007-L05', N'PINV-2026-0007', N'EG-0039', N'30', N'23.21', N'696.3', N'0', N'0', N'696.3'),
(N'PINV-2026-0007-L06', N'PINV-2026-0007', N'EG-0091', N'19', N'82.47', N'1566.93', N'0', N'0', N'1566.93'),
(N'PINV-2026-0007-L07', N'PINV-2026-0007', N'EG-0052', N'43', N'25.97', N'1116.71', N'0', N'0', N'1116.71'),
(N'PINV-2026-0007-L08', N'PINV-2026-0007', N'EG-0007', N'10', N'5.14', N'51.4', N'0', N'0', N'51.4'),
(N'PINV-2026-0008-L01', N'PINV-2026-0008', N'EG-0019', N'34', N'23.28', N'791.52', N'0', N'0', N'791.52'),
(N'PINV-2026-0008-L02', N'PINV-2026-0008', N'EG-0031', N'33', N'76.03', N'2508.99', N'0', N'0', N'2508.99'),
(N'PINV-2026-0008-L03', N'PINV-2026-0008', N'EG-0075', N'13', N'12.13', N'157.69', N'0', N'0', N'157.69'),
(N'PINV-2026-0008-L04', N'PINV-2026-0008', N'EG-0057', N'43', N'11.01', N'473.43', N'0', N'0', N'473.43'),
(N'PINV-2026-0008-L05', N'PINV-2026-0008', N'EG-0058', N'44', N'107.57', N'4733.08', N'0', N'0', N'4733.08'),
(N'PINV-2026-0008-L06', N'PINV-2026-0008', N'EG-0064', N'31', N'31.8', N'985.8', N'0', N'0', N'985.8'),
(N'PINV-2026-0008-L07', N'PINV-2026-0008', N'EG-0044', N'50', N'25.96', N'1298.0', N'0', N'0', N'1298.0'),
(N'PINV-2026-0008-L08', N'PINV-2026-0008', N'EG-0087', N'19', N'4.86', N'92.34', N'0', N'0', N'92.34');
GO

IF OBJECT_ID(N'TestData.SupplierPayments', N'U') IS NOT NULL DROP TABLE TestData.SupplierPayments;
GO
CREATE TABLE TestData.SupplierPayments
(
    [PaymentNumber] NVARCHAR(MAX) NULL,
    [SupplierCode] NVARCHAR(MAX) NULL,
    [PurchaseInvoiceNumber] NVARCHAR(MAX) NULL,
    [AmountEGP] NVARCHAR(MAX) NULL,
    [PaymentMethodCode] NVARCHAR(MAX) NULL,
    [PaymentDate] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.SupplierPayments ([PaymentNumber], [SupplierCode], [PurchaseInvoiceNumber], [AmountEGP], [PaymentMethodCode], [PaymentDate]) VALUES

(N'SPAY-0001', N'SUP001', N'PINV-2026-0001', N'11153.96', N'CASH', N'2026-10-06T00:00:00'),
(N'SPAY-0002', N'SUP002', N'PINV-2026-0002', N'10151.32', N'CARD', N'2026-10-11T00:00:00'),
(N'SPAY-0003', N'SUP003', N'PINV-2026-0003', N'2872.02', N'CASH', N'2026-10-16T00:00:00'),
(N'SPAY-0004', N'SUP004', N'PINV-2026-0004', N'5418.84', N'CARD', N'2026-10-21T00:00:00'),
(N'SPAY-0005', N'SUP005', N'PINV-2026-0005', N'11019.75', N'CASH', N'2026-10-26T00:00:00'),
(N'SPAY-0006', N'SUP006', N'PINV-2026-0006', N'1686.17', N'CARD', N'2026-10-31T00:00:00'),
(N'SPAY-0007', N'SUP001', N'PINV-2026-0007', N'9149.25', N'CASH', N'2026-11-05T00:00:00'),
(N'SPAY-0008', N'SUP002', N'PINV-2026-0008', N'11040.85', N'CARD', N'2026-11-10T00:00:00');
GO

IF OBJECT_ID(N'TestData.SalesInvoices', N'U') IS NOT NULL DROP TABLE TestData.SalesInvoices;
GO
CREATE TABLE TestData.SalesInvoices
(
    [InvoiceNumber] NVARCHAR(MAX) NULL,
    [CustomerCode] NVARCHAR(MAX) NULL,
    [WarehouseCode] NVARCHAR(MAX) NULL,
    [PriceTypeId] NVARCHAR(MAX) NULL,
    [InvoiceDate] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL,
    [SubtotalEGP] NVARCHAR(MAX) NULL,
    [DiscountTotalEGP] NVARCHAR(MAX) NULL,
    [TaxableTotalEGP] NVARCHAR(MAX) NULL,
    [PaidTotalEGP] NVARCHAR(MAX) NULL,
    [ChangeAmountEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.SalesInvoices ([InvoiceNumber], [CustomerCode], [WarehouseCode], [PriceTypeId], [InvoiceDate], [Status], [SubtotalEGP], [DiscountTotalEGP], [TaxableTotalEGP], [PaidTotalEGP], [ChangeAmountEGP]) VALUES

(N'SINV-2026-0001', N'CUS-WALK', N'WH-MAIN', N'1', N'2026-11-01T00:00:00', N'2', N'411.03', N'0', N'411.03', N'411.03', N'0'),
(N'SINV-2026-0002', N'CUS001', N'WH-MAIN', N'1', N'2026-11-01T00:00:00', N'2', N'231.61', N'0', N'231.61', N'231.61', N'0'),
(N'SINV-2026-0003', N'CUS002', N'WH-MAIN', N'1', N'2026-11-02T00:00:00', N'2', N'842.87', N'0', N'842.87', N'842.87', N'0.0'),
(N'SINV-2026-0004', N'CUS003', N'WH-MAIN', N'1', N'2026-11-02T00:00:00', N'2', N'471.06', N'0', N'471.06', N'235.53', N'0'),
(N'SINV-2026-0005', N'CUS004', N'WH-MAIN', N'1', N'2026-11-03T00:00:00', N'2', N'149.44', N'0', N'149.44', N'149.44', N'0'),
(N'SINV-2026-0006', N'CUS005', N'WH-MAIN', N'1', N'2026-11-03T00:00:00', N'2', N'330.54', N'0', N'330.54', N'330.54', N'0.0'),
(N'SINV-2026-0007', N'CUS006', N'WH-MAIN', N'1', N'2026-11-04T00:00:00', N'2', N'610.96', N'0', N'610.96', N'610.96', N'0'),
(N'SINV-2026-0008', N'CUS-WALK', N'WH-MAIN', N'1', N'2026-11-04T00:00:00', N'2', N'66.52', N'0', N'66.52', N'66.52', N'0'),
(N'SINV-2026-0009', N'CUS001', N'WH-MAIN', N'1', N'2026-11-05T00:00:00', N'2', N'1083.67', N'0', N'1083.67', N'1083.67', N'0.0'),
(N'SINV-2026-0010', N'CUS002', N'WH-MAIN', N'1', N'2026-11-05T00:00:00', N'2', N'229.1', N'0', N'229.1', N'229.1', N'0.0'),
(N'SINV-2026-0011', N'CUS003', N'WH-MAIN', N'1', N'2026-11-06T00:00:00', N'2', N'143.11', N'0', N'143.11', N'143.11', N'0'),
(N'SINV-2026-0012', N'CUS004', N'WH-MAIN', N'1', N'2026-11-06T00:00:00', N'2', N'165.87', N'0', N'165.87', N'165.87', N'0'),
(N'SINV-2026-0013', N'CUS005', N'WH-MAIN', N'1', N'2026-11-07T00:00:00', N'2', N'255.61', N'0', N'255.61', N'255.61', N'0'),
(N'SINV-2026-0014', N'CUS006', N'WH-MAIN', N'1', N'2026-11-07T00:00:00', N'2', N'470.31', N'0', N'470.31', N'470.31', N'0'),
(N'SINV-2026-0015', N'CUS-WALK', N'WH-MAIN', N'1', N'2026-11-08T00:00:00', N'2', N'427.86', N'0', N'427.86', N'427.86', N'0'),
(N'SINV-2026-0016', N'CUS001', N'WH-MAIN', N'1', N'2026-11-08T00:00:00', N'2', N'48.18', N'0', N'48.18', N'24.09', N'0'),
(N'SINV-2026-0017', N'CUS002', N'WH-MAIN', N'1', N'2026-11-09T00:00:00', N'2', N'706.3', N'0', N'706.3', N'706.3', N'0'),
(N'SINV-2026-0018', N'CUS003', N'WH-MAIN', N'1', N'2026-11-09T00:00:00', N'2', N'667.47', N'0', N'667.47', N'667.47', N'0.0'),
(N'SINV-2026-0019', N'CUS004', N'WH-MAIN', N'1', N'2026-11-10T00:00:00', N'2', N'529.13', N'0', N'529.13', N'529.13', N'0'),
(N'SINV-2026-0020', N'CUS005', N'WH-MAIN', N'1', N'2026-11-10T00:00:00', N'2', N'148.36', N'0', N'148.36', N'74.18', N'0');
GO

IF OBJECT_ID(N'TestData.SalesInvoiceLines', N'U') IS NOT NULL DROP TABLE TestData.SalesInvoiceLines;
GO
CREATE TABLE TestData.SalesInvoiceLines
(
    [LineKey] NVARCHAR(MAX) NULL,
    [InvoiceNumber] NVARCHAR(MAX) NULL,
    [SKU] NVARCHAR(MAX) NULL,
    [Quantity] NVARCHAR(MAX) NULL,
    [UnitCode] NVARCHAR(MAX) NULL,
    [UnitPriceEGP] NVARCHAR(MAX) NULL,
    [LineTotalEGP] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.SalesInvoiceLines ([LineKey], [InvoiceNumber], [SKU], [Quantity], [UnitCode], [UnitPriceEGP], [LineTotalEGP]) VALUES

(N'SINV-2026-0001-L01', N'SINV-2026-0001', N'EG-0025', N'1', N'PCS', N'36.79', N'36.79'),
(N'SINV-2026-0001-L02', N'SINV-2026-0001', N'EG-0050', N'3', N'PCS', N'6.65', N'19.95'),
(N'SINV-2026-0001-L03', N'SINV-2026-0001', N'EG-0026', N'2.886', N'KG', N'122.76', N'354.29'),
(N'SINV-2026-0002-L01', N'SINV-2026-0002', N'EG-0024', N'3.353', N'KG', N'32.23', N'108.07'),
(N'SINV-2026-0002-L02', N'SINV-2026-0002', N'EG-0002', N'5', N'PCS', N'15.48', N'77.4'),
(N'SINV-2026-0002-L03', N'SINV-2026-0002', N'EG-0064', N'1.231', N'KG', N'37.48', N'46.14'),
(N'SINV-2026-0003-L01', N'SINV-2026-0003', N'EG-0067', N'3', N'PCS', N'8.03', N'24.09'),
(N'SINV-2026-0003-L02', N'SINV-2026-0003', N'EG-0071', N'5', N'PCS', N'79.43', N'397.15'),
(N'SINV-2026-0003-L03', N'SINV-2026-0003', N'EG-0079', N'3', N'PCS', N'30.44', N'91.32'),
(N'SINV-2026-0003-L04', N'SINV-2026-0003', N'EG-0021', N'3.677', N'KG', N'48.27', N'177.49'),
(N'SINV-2026-0003-L05', N'SINV-2026-0003', N'EG-0094', N'6', N'PCS', N'25.47', N'152.82'),
(N'SINV-2026-0004-L01', N'SINV-2026-0004', N'EG-0036', N'4', N'PCS', N'19.97', N'79.88'),
(N'SINV-2026-0004-L02', N'SINV-2026-0004', N'EG-0084', N'3.59', N'KG', N'33.62', N'120.7'),
(N'SINV-2026-0004-L03', N'SINV-2026-0004', N'EG-0063', N'3', N'PCS', N'90.16', N'270.48'),
(N'SINV-2026-0005-L01', N'SINV-2026-0005', N'EG-0100', N'2', N'PCS', N'51.07', N'102.14'),
(N'SINV-2026-0005-L02', N'SINV-2026-0005', N'EG-0067', N'4', N'PCS', N'8.03', N'32.12'),
(N'SINV-2026-0005-L03', N'SINV-2026-0005', N'EG-0095', N'1', N'PCS', N'15.18', N'15.18'),
(N'SINV-2026-0006-L01', N'SINV-2026-0006', N'EG-0020', N'4', N'PCS', N'41.37', N'165.48'),
(N'SINV-2026-0006-L02', N'SINV-2026-0006', N'EG-0014', N'6', N'PCS', N'27.51', N'165.06'),
(N'SINV-2026-0007-L01', N'SINV-2026-0007', N'EG-0004', N'2.517', N'KG', N'32.46', N'81.7'),
(N'SINV-2026-0007-L02', N'SINV-2026-0007', N'EG-0064', N'3.154', N'KG', N'37.48', N'118.21'),
(N'SINV-2026-0007-L03', N'SINV-2026-0007', N'EG-0003', N'2', N'PCS', N'84.37', N'168.74'),
(N'SINV-2026-0007-L04', N'SINV-2026-0007', N'EG-0023', N'3', N'PCS', N'80.77', N'242.31'),
(N'SINV-2026-0008-L01', N'SINV-2026-0008', N'EG-0048', N'1', N'PCS', N'13.56', N'13.56'),
(N'SINV-2026-0008-L02', N'SINV-2026-0008', N'EG-0039', N'1', N'PCS', N'29.54', N'29.54'),
(N'SINV-2026-0008-L03', N'SINV-2026-0008', N'EG-0009', N'2', N'PCS', N'11.71', N'23.42'),
(N'SINV-2026-0009-L01', N'SINV-2026-0009', N'EG-0038', N'5', N'BOX', N'159.11', N'795.55'),
(N'SINV-2026-0009-L02', N'SINV-2026-0009', N'EG-0002', N'5', N'PCS', N'15.48', N'77.4'),
(N'SINV-2026-0009-L03', N'SINV-2026-0009', N'EG-0051', N'2', N'PCS', N'87.75', N'175.5'),
(N'SINV-2026-0009-L04', N'SINV-2026-0009', N'EG-0035', N'2', N'PCS', N'17.61', N'35.22'),
(N'SINV-2026-0010-L01', N'SINV-2026-0010', N'EG-0053', N'3', N'PCS', N'49.73', N'149.19'),
(N'SINV-2026-0010-L02', N'SINV-2026-0010', N'EG-0057', N'1', N'PCS', N'15.42', N'15.42'),
(N'SINV-2026-0010-L03', N'SINV-2026-0010', N'EG-0009', N'2', N'PCS', N'11.71', N'23.42'),
(N'SINV-2026-0010-L04', N'SINV-2026-0010', N'EG-0088', N'3', N'PCS', N'13.69', N'41.07'),
(N'SINV-2026-0011-L01', N'SINV-2026-0011', N'EG-0035', N'2', N'PCS', N'17.61', N'35.22'),
(N'SINV-2026-0011-L02', N'SINV-2026-0011', N'EG-0041', N'2.048', N'KG', N'52.68', N'107.89'),
(N'SINV-2026-0012-L01', N'SINV-2026-0012', N'EG-0077', N'4', N'PCS', N'12.96', N'51.84'),
(N'SINV-2026-0012-L02', N'SINV-2026-0012', N'EG-0002', N'4', N'PCS', N'15.48', N'61.92'),
(N'SINV-2026-0012-L03', N'SINV-2026-0012', N'EG-0084', N'1.55', N'KG', N'33.62', N'52.11'),
(N'SINV-2026-0013-L01', N'SINV-2026-0013', N'EG-0050', N'6', N'PCS', N'6.65', N'39.9'),
(N'SINV-2026-0013-L02', N'SINV-2026-0013', N'EG-0076', N'3', N'PCS', N'18.33', N'54.99'),
(N'SINV-2026-0013-L03', N'SINV-2026-0013', N'EG-0075', N'2', N'PCS', N'17.18', N'34.36'),
(N'SINV-2026-0013-L04', N'SINV-2026-0013', N'EG-0065', N'2', N'PCS', N'38.31', N'76.62'),
(N'SINV-2026-0013-L05', N'SINV-2026-0013', N'EG-0064', N'1.327', N'KG', N'37.48', N'49.74'),
(N'SINV-2026-0014-L01', N'SINV-2026-0014', N'EG-0060', N'1', N'PCS', N'50.64', N'50.64'),
(N'SINV-2026-0014-L02', N'SINV-2026-0014', N'EG-0035', N'6', N'PCS', N'17.61', N'105.66'),
(N'SINV-2026-0014-L03', N'SINV-2026-0014', N'EG-0031', N'1', N'PCS', N'90.22', N'90.22'),
(N'SINV-2026-0014-L04', N'SINV-2026-0014', N'EG-0032', N'5', N'PCS', N'38.81', N'194.05'),
(N'SINV-2026-0014-L05', N'SINV-2026-0014', N'EG-0062', N'2', N'PCS', N'14.87', N'29.74'),
(N'SINV-2026-0015-L01', N'SINV-2026-0015', N'EG-0056', N'2', N'PCS', N'21.37', N'42.74'),
(N'SINV-2026-0015-L02', N'SINV-2026-0015', N'EG-0027', N'1', N'PCS', N'8.44', N'8.44'),
(N'SINV-2026-0015-L03', N'SINV-2026-0015', N'EG-0100', N'6', N'PCS', N'51.07', N'306.42'),
(N'SINV-2026-0015-L04', N'SINV-2026-0015', N'EG-0009', N'6', N'PCS', N'11.71', N'70.26'),
(N'SINV-2026-0016-L01', N'SINV-2026-0016', N'EG-0049', N'2', N'PCS', N'11.13', N'22.26'),
(N'SINV-2026-0016-L02', N'SINV-2026-0016', N'EG-0077', N'2', N'PCS', N'12.96', N'25.92'),
(N'SINV-2026-0017-L01', N'SINV-2026-0017', N'EG-0048', N'6', N'PCS', N'13.56', N'81.36'),
(N'SINV-2026-0017-L02', N'SINV-2026-0017', N'EG-0061', N'1.185', N'KG', N'42.21', N'50.02'),
(N'SINV-2026-0017-L03', N'SINV-2026-0017', N'EG-0066', N'3.194', N'KG', N'126.67', N'404.58'),
(N'SINV-2026-0017-L04', N'SINV-2026-0017', N'EG-0081', N'3.303', N'KG', N'51.57', N'170.34'),
(N'SINV-2026-0018-L01', N'SINV-2026-0018', N'EG-0041', N'2.036', N'KG', N'52.68', N'107.26'),
(N'SINV-2026-0018-L02', N'SINV-2026-0018', N'EG-0070', N'3', N'PCS', N'5.38', N'16.14'),
(N'SINV-2026-0018-L03', N'SINV-2026-0018', N'EG-0026', N'3.846', N'KG', N'122.76', N'472.13'),
(N'SINV-2026-0018-L04', N'SINV-2026-0018', N'EG-0090', N'4', N'PCS', N'6.42', N'25.68'),
(N'SINV-2026-0018-L05', N'SINV-2026-0018', N'EG-0057', N'3', N'PCS', N'15.42', N'46.26'),
(N'SINV-2026-0019-L01', N'SINV-2026-0019', N'EG-0061', N'1.724', N'KG', N'42.21', N'72.77'),
(N'SINV-2026-0019-L02', N'SINV-2026-0019', N'EG-0051', N'5', N'PCS', N'87.75', N'438.75'),
(N'SINV-2026-0019-L03', N'SINV-2026-0019', N'EG-0035', N'1', N'PCS', N'17.61', N'17.61'),
(N'SINV-2026-0020-L01', N'SINV-2026-0020', N'EG-0055', N'5', N'PCS', N'17.69', N'88.45'),
(N'SINV-2026-0020-L02', N'SINV-2026-0020', N'EG-0036', N'3', N'PCS', N'19.97', N'59.91');
GO

IF OBJECT_ID(N'TestData.SalesPayments', N'U') IS NOT NULL DROP TABLE TestData.SalesPayments;
GO
CREATE TABLE TestData.SalesPayments
(
    [PaymentKey] NVARCHAR(MAX) NULL,
    [InvoiceNumber] NVARCHAR(MAX) NULL,
    [PaymentMethodCode] NVARCHAR(MAX) NULL,
    [AmountEGP] NVARCHAR(MAX) NULL,
    [PaymentDate] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.SalesPayments ([PaymentKey], [InvoiceNumber], [PaymentMethodCode], [AmountEGP], [PaymentDate], [Status]) VALUES

(N'SPAYM-0001', N'SINV-2026-0001', N'CASH', N'411.03', N'2026-11-01T00:00:00', N'1'),
(N'SPAYM-0002', N'SINV-2026-0002', N'CASH', N'231.61', N'2026-11-01T00:00:00', N'1'),
(N'SPAYM-0003', N'SINV-2026-0003', N'CARD', N'842.87', N'2026-11-02T00:00:00', N'1'),
(N'SPAYM-0004', N'SINV-2026-0004', N'CASH', N'235.53', N'2026-11-02T00:00:00', N'1'),
(N'SPAYM-0005', N'SINV-2026-0005', N'CASH', N'149.44', N'2026-11-03T00:00:00', N'1'),
(N'SPAYM-0006', N'SINV-2026-0006', N'CARD', N'330.54', N'2026-11-03T00:00:00', N'1'),
(N'SPAYM-0007', N'SINV-2026-0007', N'CASH', N'610.96', N'2026-11-04T00:00:00', N'1'),
(N'SPAYM-0008', N'SINV-2026-0008', N'CASH', N'66.52', N'2026-11-04T00:00:00', N'1'),
(N'SPAYM-0009', N'SINV-2026-0009', N'CARD', N'1083.67', N'2026-11-05T00:00:00', N'1'),
(N'SPAYM-0010', N'SINV-2026-0010', N'CASH', N'229.1', N'2026-11-05T00:00:00', N'1'),
(N'SPAYM-0011', N'SINV-2026-0011', N'CASH', N'143.11', N'2026-11-06T00:00:00', N'1'),
(N'SPAYM-0012', N'SINV-2026-0012', N'CARD', N'165.87', N'2026-11-06T00:00:00', N'1'),
(N'SPAYM-0013', N'SINV-2026-0013', N'CASH', N'255.61', N'2026-11-07T00:00:00', N'1'),
(N'SPAYM-0014', N'SINV-2026-0014', N'CASH', N'470.31', N'2026-11-07T00:00:00', N'1'),
(N'SPAYM-0015', N'SINV-2026-0015', N'CARD', N'427.86', N'2026-11-08T00:00:00', N'1'),
(N'SPAYM-0016', N'SINV-2026-0016', N'CASH', N'24.09', N'2026-11-08T00:00:00', N'1'),
(N'SPAYM-0017', N'SINV-2026-0017', N'CASH', N'706.3', N'2026-11-09T00:00:00', N'1'),
(N'SPAYM-0018', N'SINV-2026-0018', N'CARD', N'667.47', N'2026-11-09T00:00:00', N'1'),
(N'SPAYM-0019', N'SINV-2026-0019', N'CASH', N'529.13', N'2026-11-10T00:00:00', N'1'),
(N'SPAYM-0020', N'SINV-2026-0020', N'CASH', N'74.18', N'2026-11-10T00:00:00', N'1');
GO

IF OBJECT_ID(N'TestData.CustomerPayments', N'U') IS NOT NULL DROP TABLE TestData.CustomerPayments;
GO
CREATE TABLE TestData.CustomerPayments
(
    [PaymentNumber] NVARCHAR(MAX) NULL,
    [CustomerCode] NVARCHAR(MAX) NULL,
    [AmountEGP] NVARCHAR(MAX) NULL,
    [PaymentMethodCode] NVARCHAR(MAX) NULL,
    [PaymentDate] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.CustomerPayments ([PaymentNumber], [CustomerCode], [AmountEGP], [PaymentMethodCode], [PaymentDate]) VALUES

(N'CPAY-001', N'CUS001', N'588.37', N'CASH', N'2026-11-21T12:00:00'),
(N'CPAY-002', N'CUS002', N'267.56', N'CASH', N'2026-11-22T12:00:00'),
(N'CPAY-003', N'CUS003', N'283.49', N'CASH', N'2026-11-23T12:00:00'),
(N'CPAY-004', N'CUS004', N'244.28', N'CASH', N'2026-11-24T12:00:00'),
(N'CPAY-005', N'CUS005', N'555.87', N'CASH', N'2026-11-25T12:00:00'),
(N'CPAY-006', N'CUS006', N'387.44', N'CASH', N'2026-11-26T12:00:00');
GO

IF OBJECT_ID(N'TestData.SalesReturns', N'U') IS NOT NULL DROP TABLE TestData.SalesReturns;
GO
CREATE TABLE TestData.SalesReturns
(
    [ReturnNumber] NVARCHAR(MAX) NULL,
    [OriginalInvoiceNumber] NVARCHAR(MAX) NULL,
    [SKU] NVARCHAR(MAX) NULL,
    [Quantity] NVARCHAR(MAX) NULL,
    [UnitPriceEGP] NVARCHAR(MAX) NULL,
    [ReturnDate] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.SalesReturns ([ReturnNumber], [OriginalInvoiceNumber], [SKU], [Quantity], [UnitPriceEGP], [ReturnDate], [Status]) VALUES

(N'SRET-0003', N'SINV-2026-0003', N'EG-0067', N'1.5', N'8.03', N'2026-11-25T10:00:00', N'Posted'),
(N'SRET-0009', N'SINV-2026-0009', N'EG-0038', N'2.5', N'159.11', N'2026-11-25T10:00:00', N'Posted'),
(N'SRET-0015', N'SINV-2026-0015', N'EG-0056', N'1.0', N'21.37', N'2026-11-25T10:00:00', N'Posted');
GO

IF OBJECT_ID(N'TestData.PurchaseReturns', N'U') IS NOT NULL DROP TABLE TestData.PurchaseReturns;
GO
CREATE TABLE TestData.PurchaseReturns
(
    [ReturnNumber] NVARCHAR(MAX) NULL,
    [OriginalInvoiceNumber] NVARCHAR(MAX) NULL,
    [SKU] NVARCHAR(MAX) NULL,
    [Quantity] NVARCHAR(MAX) NULL,
    [UnitCostEGP] NVARCHAR(MAX) NULL,
    [ReturnDate] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.PurchaseReturns ([ReturnNumber], [OriginalInvoiceNumber], [SKU], [Quantity], [UnitCostEGP], [ReturnDate], [Status]) VALUES

(N'PRET-0002', N'PINV-2026-0002', N'EG-0098', N'8.4', N'102.19', N'2026-11-25T11:00:00', N'Posted'),
(N'PRET-0006', N'PINV-2026-0006', N'EG-0030', N'9.8', N'3.86', N'2026-11-25T11:00:00', N'Posted');
GO

IF OBJECT_ID(N'TestData.CashSessions', N'U') IS NOT NULL DROP TABLE TestData.CashSessions;
GO
CREATE TABLE TestData.CashSessions
(
    [SessionCode] NVARCHAR(MAX) NULL,
    [CashRegisterCode] NVARCHAR(MAX) NULL,
    [OpeningBalanceEGP] NVARCHAR(MAX) NULL,
    [OpenedAtUtc] NVARCHAR(MAX) NULL,
    [OpenedByUserId] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL,
    [ClosedAtUtc] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.CashSessions ([SessionCode], [CashRegisterCode], [OpeningBalanceEGP], [OpenedAtUtc], [OpenedByUserId], [Status], [ClosedAtUtc]) VALUES

(N'CS-2026-1101', N'MAIN', N'1000', N'2026-11-01T08:00:00', N'1', N'Open', NULL),
(N'CS-2026-1102', N'MAIN', N'1500', N'2026-11-02T08:00:00', N'1', N'Closed', N'2026-11-02T22:00:00');
GO

IF OBJECT_ID(N'TestData.CashTransactions', N'U') IS NOT NULL DROP TABLE TestData.CashTransactions;
GO
CREATE TABLE TestData.CashTransactions
(
    [TransactionCode] NVARCHAR(MAX) NULL,
    [SessionCode] NVARCHAR(MAX) NULL,
    [TransactionType] NVARCHAR(MAX) NULL,
    [Direction] NVARCHAR(MAX) NULL,
    [AmountEGP] NVARCHAR(MAX) NULL,
    [TransactionDateUtc] NVARCHAR(MAX) NULL,
    [Description] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.CashTransactions ([TransactionCode], [SessionCode], [TransactionType], [Direction], [AmountEGP], [TransactionDateUtc], [Description]) VALUES

(N'CTX-0001', N'CS-2026-1101', N'1', N'1', N'1000', N'2026-11-01T08:00:00', N'Opening balance'),
(N'CTX-0002', N'CS-2026-1101', N'2', N'1', N'650', N'2026-11-01T10:00:00', N'Sales receipts'),
(N'CTX-0003', N'CS-2026-1102', N'5', N'2', N'350', N'2026-11-02T15:00:00', N'Electricity expense'),
(N'CTX-0004', N'CS-2026-1102', N'6', N'1', N'500', N'2026-11-02T18:00:00', N'Cash deposit');
GO

IF OBJECT_ID(N'TestData.Expenses', N'U') IS NOT NULL DROP TABLE TestData.Expenses;
GO
CREATE TABLE TestData.Expenses
(
    [ExpenseNumber] NVARCHAR(MAX) NULL,
    [CategoryCode] NVARCHAR(MAX) NULL,
    [SessionCode] NVARCHAR(MAX) NULL,
    [AmountEGP] NVARCHAR(MAX) NULL,
    [ExpenseDateUtc] NVARCHAR(MAX) NULL,
    [Description] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Expenses ([ExpenseNumber], [CategoryCode], [SessionCode], [AmountEGP], [ExpenseDateUtc], [Description], [Status]) VALUES

(N'EXP-0001', N'UTILITIES', N'CS-2026-1102', N'350', N'2026-11-02T15:00:00', N'فاتورة كهرباء', N'2'),
(N'EXP-0002', N'TRANSPORT', N'CS-2026-1102', N'120', N'2026-11-02T16:00:00', N'نقل بضاعة', N'2'),
(N'EXP-0003', N'MAINTENANCE', N'CS-2026-1102', N'200', N'2026-11-02T17:00:00', N'صيانة معدات', N'1');
GO

IF OBJECT_ID(N'TestData.Roles', N'U') IS NOT NULL DROP TABLE TestData.Roles;
GO
CREATE TABLE TestData.Roles
(
    [RoleKey] NVARCHAR(MAX) NULL,
    [Code] NVARCHAR(MAX) NULL,
    [NameAr] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Roles ([RoleKey], [Code], [NameAr]) VALUES

(N'ROLE-ADMIN', N'ADMIN', N'مدير النظام'),
(N'ROLE-CASHIER', N'CASHIER', N'كاشير'),
(N'ROLE-STOCK', N'STOCK', N'مسؤول مخزون');
GO

IF OBJECT_ID(N'TestData.Users', N'U') IS NOT NULL DROP TABLE TestData.Users;
GO
CREATE TABLE TestData.Users
(
    [UserKey] NVARCHAR(MAX) NULL,
    [UserName] NVARCHAR(MAX) NULL,
    [DisplayName] NVARCHAR(MAX) NULL,
    [Status] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.Users ([UserKey], [UserName], [DisplayName], [Status]) VALUES

(N'USR-ADMIN', N'admin', N'مدير النظام', N'Active'),
(N'USR-CASHIER', N'cashier01', N'كاشير تجريبي', N'Active'),
(N'USR-STOCK', N'stock01', N'مسؤول مخزون تجريبي', N'Active');
GO

IF OBJECT_ID(N'TestData.UserRoles', N'U') IS NOT NULL DROP TABLE TestData.UserRoles;
GO
CREATE TABLE TestData.UserRoles
(
    [UserKey] NVARCHAR(MAX) NULL,
    [RoleKey] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.UserRoles ([UserKey], [RoleKey]) VALUES

(N'USR-ADMIN', N'ROLE-ADMIN'),
(N'USR-CASHIER', N'ROLE-CASHIER'),
(N'USR-STOCK', N'ROLE-STOCK');
GO

IF OBJECT_ID(N'TestData.AuditSamples', N'U') IS NOT NULL DROP TABLE TestData.AuditSamples;
GO
CREATE TABLE TestData.AuditSamples
(
    [EntityName] NVARCHAR(MAX) NULL,
    [Action] NVARCHAR(MAX) NULL,
    [EntityKey] NVARCHAR(MAX) NULL,
    [UserKey] NVARCHAR(MAX) NULL,
    [OccurredAtUtc] NVARCHAR(MAX) NULL,
    [Description] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.AuditSamples ([EntityName], [Action], [EntityKey], [UserKey], [OccurredAtUtc], [Description]) VALUES

(N'Catalog.Products', N'INSERT', N'EG-0001', N'USR-ADMIN', N'2026-11-01T08:10:00', N'إضافة منتج تجريبي'),
(N'Sales.SalesInvoices', N'POST', N'SINV-2026-0001', N'USR-CASHIER', N'2026-11-01T10:00:00', N'ترحيل فاتورة بيع'),
(N'Inventory.StockMovements', N'INSERT', N'EG-0001', N'USR-STOCK', N'2026-11-01T10:01:00', N'حركة مخزون تجريبية');
GO

IF OBJECT_ID(N'TestData.TestScenarios', N'U') IS NOT NULL DROP TABLE TestData.TestScenarios;
GO
CREATE TABLE TestData.TestScenarios
(
    [ScenarioCode] NVARCHAR(MAX) NULL,
    [ScenarioName] NVARCHAR(MAX) NULL,
    [RelatedSheets] NVARCHAR(MAX) NULL,
    [ExpectedBehavior] NVARCHAR(MAX) NULL
);
GO

INSERT INTO TestData.TestScenarios ([ScenarioCode], [ScenarioName], [RelatedSheets], [ExpectedBehavior]) VALUES

(N'SCN-01', N'شراء وترحيل', N'PurchaseInvoices + Lines', N'ترحيل فاتورة شراء يجب أن يزيد رصيد المخزون وينشئ StockMovement من النوع PurchaseReceipt.'),
(N'SCN-02', N'بيع نقدي', N'SalesInvoices + Lines + Payments', N'ترحيل فاتورة بيع نقدية يجب أن يخصم المخزون ويسجل حركة Sale ويحدث الخزينة.'),
(N'SCN-03', N'بيع آجل', N'SalesInvoices + CustomerPayments', N'فاتورة عميل آجل تنشئ مديونية، والتحصيل اللاحق يخفض الرصيد.'),
(N'SCN-04', N'مرتجع بيع', N'SalesReturns', N'المرتجع المرتبط بفاتورة أصلية يعيد الكمية للمخزون ويعكس القيمة المالية حسب سياسة النظام.'),
(N'SCN-05', N'مرتجع شراء', N'PurchaseReturns', N'مرتجع شراء مرتبط بمصدره يخصم المخزون ويحدث حساب المورد.'),
(N'SCN-06', N'جلسة خزينة', N'CashSessions + CashTransactions', N'فتح الجلسة، تسجيل المقبوضات والمدفوعات، ثم الإغلاق ومقارنة الرصيد المتوقع بالفعلي.'),
(N'SCN-07', N'مصروف', N'Expenses', N'اختبار Draft ثم Posted، وربط المصروف بالجلسة وطريقة الدفع.'),
(N'SCN-08', N'بيع بالوزن', N'Products + ProductUnits', N'اختبار كميات عشرية مثل 0.375 كجم مع DecimalPlaces مناسبة.'),
(N'SCN-09', N'جرد وتسوية', N'OpeningStock + StockMovements', N'مطابقة الرصيد الدفتري مع الجرد الفعلي وإنشاء Adjustment/CountVariance.'),
(N'SCN-10', N'صلاحيات', N'Users + Roles + UserRoles', N'التأكد أن الكاشير لا يستطيع تعديل إعدادات المخزون أو المستخدمين.'),
(N'SCN-11', N'تعدد الأسعار', N'PriceTypes + Products', N'مقارنة سعر القطاعي والجملة وسعر الشراء لنفس وحدة المنتج.'),
(N'SCN-12', N'تدقيق', N'AuditSamples', N'تسجيل المستخدم والعملية والتوقيت والكيان المرجعي.');
GO


/* Validation counts */
SELECT 'Products' AS Dataset, COUNT(*) AS RowsCount FROM TestData.Products
UNION ALL SELECT 'Suppliers', COUNT(*) FROM TestData.Suppliers
UNION ALL SELECT 'Customers', COUNT(*) FROM TestData.Customers
UNION ALL SELECT 'PurchaseInvoices', COUNT(*) FROM TestData.PurchaseInvoices
UNION ALL SELECT 'SalesInvoices', COUNT(*) FROM TestData.SalesInvoices
UNION ALL SELECT 'SalesInvoiceLines', COUNT(*) FROM TestData.SalesInvoiceLines;
GO
