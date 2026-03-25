using System.Collections.Generic;

namespace RealEstateMod;

public static class PropertyCatalog
{
    public static List<PropertyData> GetAllProperties()
    {
        return new List<PropertyData>
        {
            // ===================== DOCKS =====================
            // Commercial (global income from business rent)
            new() { Id = "dock_pier_stall",   Name = "Fishing Pier Stall",       Type = PropertyType.Retail,      Region = PropertyRegion.Docks,     PurchasePrice = 5000f,   DailyIncome = 180f },
            new() { Id = "dock_container",    Name = "Cargo Container Lot",      Type = PropertyType.Industrial,  Region = PropertyRegion.Docks,     PurchasePrice = 7500f,   DailyIncome = 275f },
            new() { Id = "dock_piss_hut",     Name = "The Piss Hut",             Type = PropertyType.Gastro,      Region = PropertyRegion.Docks,     PurchasePrice = 15000f,  DailyIncome = 550f },
            new() { Id = "dock_slop",         Name = "Slop Shop",                Type = PropertyType.Gastro,      Region = PropertyRegion.Docks,     PurchasePrice = 20000f,  DailyIncome = 730f },
            new() { Id = "dock_randys",       Name = "Randy's Bait & Tackle",    Type = PropertyType.Retail,      Region = PropertyRegion.Docks,     PurchasePrice = 25000f,  DailyIncome = 910f },
            new() { Id = "dock_fish_wh",      Name = "Fish Warehouse",           Type = PropertyType.Industrial,  Region = PropertyRegion.Docks,     PurchasePrice = 30000f,  DailyIncome = 1090f },
            new() { Id = "dock_brick_wh",     Name = "Brick Warehouse",          Type = PropertyType.Industrial,  Region = PropertyRegion.Docks,     PurchasePrice = 35000f,  DailyIncome = 1270f },
            new() { Id = "dock_industrial",   Name = "Docks Industrial Building",Type = PropertyType.Industrial,  Region = PropertyRegion.Docks,     PurchasePrice = 40000f,  DailyIncome = 1450f },
            // Residential (income ONLY from tenant rent)
            new() { Id = "dock_harbor_apt",   Name = "Harbor Apartments",        Type = PropertyType.Residential, Region = PropertyRegion.Docks,     PurchasePrice = 35000f,  DailyIncome = 0f, ApartmentCount = 3 },
            new() { Id = "dock_worker_house", Name = "Dock Worker Housing",      Type = PropertyType.Residential, Region = PropertyRegion.Docks,     PurchasePrice = 18000f,  DailyIncome = 0f, ApartmentCount = 2 },

            // ===================== DOWNTOWN =====================
            // Commercial
            new() { Id = "down_newsstand",    Name = "Newspaper Stand",          Type = PropertyType.Retail,      Region = PropertyRegion.Downtown,  PurchasePrice = 5500f,   DailyIncome = 200f },
            new() { Id = "down_foodcart",     Name = "Street Food Cart",         Type = PropertyType.Gastro,      Region = PropertyRegion.Downtown,  PurchasePrice = 6000f,   DailyIncome = 220f },
            new() { Id = "down_barber",       Name = "Barbershop",               Type = PropertyType.Retail,      Region = PropertyRegion.Downtown,  PurchasePrice = 30000f,  DailyIncome = 1090f },
            new() { Id = "down_corner",       Name = "Corner Store",             Type = PropertyType.Retail,      Region = PropertyRegion.Downtown,  PurchasePrice = 35000f,  DailyIncome = 1270f },
            new() { Id = "down_pawn",         Name = "Pawn Shop",                Type = PropertyType.Retail,      Region = PropertyRegion.Downtown,  PurchasePrice = 45000f,  DailyIncome = 1640f },
            new() { Id = "down_buds",         Name = "Bud's Bar",                Type = PropertyType.Gastro,      Region = PropertyRegion.Downtown,  PurchasePrice = 50000f,  DailyIncome = 1820f },
            new() { Id = "down_taco",         Name = "Taco Ticklers",            Type = PropertyType.Gastro,      Region = PropertyRegion.Downtown,  PurchasePrice = 55000f,  DailyIncome = 2000f },
            new() { Id = "down_chinese",      Name = "Chinese Restaurant",       Type = PropertyType.Gastro,      Region = PropertyRegion.Downtown,  PurchasePrice = 60000f,  DailyIncome = 2180f },
            new() { Id = "down_crimson",      Name = "Crimson Canary",           Type = PropertyType.Gastro,      Region = PropertyRegion.Downtown,  PurchasePrice = 70000f,  DailyIncome = 2550f },
            new() { Id = "down_post",         Name = "Post Office",              Type = PropertyType.Commercial,  Region = PropertyRegion.Downtown,  PurchasePrice = 80000f,  DailyIncome = 2900f },
            new() { Id = "down_courthouse",   Name = "Courthouse",               Type = PropertyType.Premium,     Region = PropertyRegion.Downtown,  PurchasePrice = 200000f, DailyIncome = 7270f },
            new() { Id = "down_bank",         Name = "Hyland Bank",              Type = PropertyType.Premium,     Region = PropertyRegion.Downtown,  PurchasePrice = 250000f, DailyIncome = 9100f },
            // Residential
            new() { Id = "down_city_lofts",   Name = "City Center Lofts",        Type = PropertyType.Residential, Region = PropertyRegion.Downtown,  PurchasePrice = 75000f,  DailyIncome = 0f, ApartmentCount = 5 },
            new() { Id = "down_studio",       Name = "Downtown Studio",          Type = PropertyType.Residential, Region = PropertyRegion.Downtown,  PurchasePrice = 25000f,  DailyIncome = 0f, ApartmentCount = 2 },

            // ===================== SUBURBIA =====================
            // Commercial
            new() { Id = "sub_garage",        Name = "Garage Workshop",          Type = PropertyType.Industrial,  Region = PropertyRegion.Suburbia,  PurchasePrice = 8000f,   DailyIncome = 290f },
            // Residential — Houses (1 tenant each, rent = old DailyIncome)
            new() { Id = "sub_garden_shed",   Name = "Garden Shed Rental",       Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 5000f,   DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_mick",          Name = "Mick's House",             Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 22000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_carl",          Name = "Carl's House",             Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 25000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_webster",       Name = "Webster House",            Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 26000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_knight",        Name = "Knight House",             Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 27000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_charles",       Name = "Charles' House",           Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 28000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_wilkinson",     Name = "Wilkinson House",          Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 28000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_stevenson",     Name = "Stevenson House",          Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 29000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_holt",          Name = "Holt House",               Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 30000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_kyle",          Name = "Kyle & Austin's House",    Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 30000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_thompson",      Name = "Thompson House",           Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 31000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_kennedy",       Name = "Kennedy House",            Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 32000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_sherman",       Name = "Sherman House",            Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 33000f,  DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "sub_george",        Name = "George & Molly's House",   Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 35000f,  DailyIncome = 0f, ApartmentCount = 1 },
            // Residential — Apartments
            new() { Id = "sub_maple_apt",     Name = "Maple Street Apartments",  Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 45000f,  DailyIncome = 0f, ApartmentCount = 4 },
            new() { Id = "sub_pine_duplex",   Name = "Pine Road Duplex",         Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 22000f,  DailyIncome = 0f, ApartmentCount = 2 },
            new() { Id = "sub_oak_complex",   Name = "Oak Avenue Complex",       Type = PropertyType.Residential, Region = PropertyRegion.Suburbia,  PurchasePrice = 80000f,  DailyIncome = 0f, ApartmentCount = 6 },

            // ===================== NORTHTOWN =====================
            // Commercial
            new() { Id = "north_toolshed",    Name = "Tool Shed",                Type = PropertyType.Industrial,  Region = PropertyRegion.Northtown, PurchasePrice = 6500f,   DailyIncome = 235f },
            new() { Id = "north_parking",     Name = "Parking Lot",              Type = PropertyType.Commercial,  Region = PropertyRegion.Northtown, PurchasePrice = 7000f,   DailyIncome = 255f },
            new() { Id = "north_sauer",       Name = "Sauerkraut Supreme",       Type = PropertyType.Gastro,      Region = PropertyRegion.Northtown, PurchasePrice = 45000f,  DailyIncome = 1640f },
            new() { Id = "north_warehouse",   Name = "North Warehouse",          Type = PropertyType.Industrial,  Region = PropertyRegion.Northtown, PurchasePrice = 50000f,  DailyIncome = 1820f },
            new() { Id = "north_hardware",    Name = "Dan's Hardware",           Type = PropertyType.Commercial,  Region = PropertyRegion.Northtown, PurchasePrice = 85000f,  DailyIncome = 3100f },
            new() { Id = "north_fire",        Name = "Fire Station",             Type = PropertyType.Commercial,  Region = PropertyRegion.Northtown, PurchasePrice = 90000f,  DailyIncome = 3270f },
            new() { Id = "north_super",       Name = "Supermarket",              Type = PropertyType.Commercial,  Region = PropertyRegion.Northtown, PurchasePrice = 120000f, DailyIncome = 4360f },
            new() { Id = "north_hospital",    Name = "Hyland Medical",           Type = PropertyType.Premium,     Region = PropertyRegion.Northtown, PurchasePrice = 300000f, DailyIncome = 10900f },
            // Residential
            new() { Id = "north_flats",       Name = "Northside Flats",          Type = PropertyType.Residential, Region = PropertyRegion.Northtown, PurchasePrice = 38000f,  DailyIncome = 0f, ApartmentCount = 3 },
            new() { Id = "north_loft",        Name = "Industrial Loft",          Type = PropertyType.Residential, Region = PropertyRegion.Northtown, PurchasePrice = 20000f,  DailyIncome = 0f, ApartmentCount = 2 },

            // ===================== UPTOWN =====================
            // Commercial
            new() { Id = "up_flower",         Name = "Flower Kiosk",             Type = PropertyType.Retail,      Region = PropertyRegion.Uptown,    PurchasePrice = 10000f,  DailyIncome = 360f },
            new() { Id = "up_valet",          Name = "Valet Parking",            Type = PropertyType.Commercial,  Region = PropertyRegion.Uptown,    PurchasePrice = 12000f,  DailyIncome = 435f },
            new() { Id = "up_boutique",       Name = "Boutique Store",           Type = PropertyType.Retail,      Region = PropertyRegion.Uptown,    PurchasePrice = 90000f,  DailyIncome = 3270f },
            new() { Id = "up_rays",           Name = "Ray's Realty",             Type = PropertyType.Commercial,  Region = PropertyRegion.Uptown,    PurchasePrice = 150000f, DailyIncome = 5450f },
            new() { Id = "up_dealership",     Name = "Dealership",               Type = PropertyType.Premium,     Region = PropertyRegion.Uptown,    PurchasePrice = 200000f, DailyIncome = 7270f },
            new() { Id = "up_casino",         Name = "Casino",                   Type = PropertyType.Premium,     Region = PropertyRegion.Uptown,    PurchasePrice = 280000f, DailyIncome = 10200f },
            // Residential — Premium houses (1 tenant, high rent)
            new() { Id = "up_mayor",          Name = "Mayor's Mansion",          Type = PropertyType.Residential, Region = PropertyRegion.Uptown,    PurchasePrice = 150000f, DailyIncome = 0f, ApartmentCount = 1 },
            new() { Id = "up_penthouse",      Name = "Luxury Penthouse Suites",  Type = PropertyType.Residential, Region = PropertyRegion.Uptown,    PurchasePrice = 120000f, DailyIncome = 0f, ApartmentCount = 4 },
            new() { Id = "up_residences",     Name = "Uptown Residences",        Type = PropertyType.Residential, Region = PropertyRegion.Uptown,    PurchasePrice = 150000f, DailyIncome = 0f, ApartmentCount = 6 },

            // ===================== WESTVILLE =====================
            // Commercial
            new() { Id = "west_roadside",     Name = "Roadside Stand",           Type = PropertyType.Retail,      Region = PropertyRegion.Westville, PurchasePrice = 5000f,   DailyIncome = 180f },
            new() { Id = "west_storage",      Name = "Storage Unit",             Type = PropertyType.Industrial,  Region = PropertyRegion.Westville, PurchasePrice = 8500f,   DailyIncome = 310f },
            new() { Id = "west_genghis",      Name = "Genghis's Barn",           Type = PropertyType.Commercial,  Region = PropertyRegion.Westville, PurchasePrice = 35000f,  DailyIncome = 1270f },
            new() { Id = "west_thrifty",      Name = "Thrifty Threads",          Type = PropertyType.Retail,      Region = PropertyRegion.Westville, PurchasePrice = 35000f,  DailyIncome = 1270f },
            new() { Id = "west_hank",         Name = "Handy Hank's",             Type = PropertyType.Retail,      Region = PropertyRegion.Westville, PurchasePrice = 40000f,  DailyIncome = 1450f },
            new() { Id = "west_motel",        Name = "Benji's Motel",            Type = PropertyType.Commercial,  Region = PropertyRegion.Westville, PurchasePrice = 60000f,  DailyIncome = 2180f },
            // Residential
            new() { Id = "west_apartments",   Name = "Westville Apartments",     Type = PropertyType.Residential, Region = PropertyRegion.Westville, PurchasePrice = 32000f,  DailyIncome = 0f, ApartmentCount = 3 },
            new() { Id = "west_cottages",     Name = "Rural Cottages",           Type = PropertyType.Residential, Region = PropertyRegion.Westville, PurchasePrice = 16000f,  DailyIncome = 0f, ApartmentCount = 2 },
        };
    }
}
