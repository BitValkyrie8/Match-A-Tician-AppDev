using MatchATician.Models;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Data
{
    public static class SeedData
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            // 1. Seed the 29 Advocacy Tags (Platforms) from prototype
            if (!await context.Platforms.AnyAsync())
            {
                var platformNames = new[]
                {
                    "Agriculture",
                    "Anti-Corruption",
                    "Digital Governance",
                    "Disaster Preparedness",
                    "Economy",
                    "Education",
                    "Energy",
                    "Environment",
                    "Fisheries",
                    "Food Security",
                    "Foreign Policy",
                    "Healthcare",
                    "Housing",
                    "Indigenous Peoples",
                    "Infrastructure",
                    "Jobs and Labor",
                    "Justice Reform",
                    "Mental Health",
                    "Migrant Workers",
                    "MSME",
                    "Peace and Order",
                    "Science and Technology",
                    "Senior Citizens",
                    "Social Welfare",
                    "Taxation",
                    "Tourism",
                    "Transportation",
                    "Women and Children",
                    "Youth"
                };

                var platforms = platformNames
                    .Select(name => new Platform { Name = name })
                    .ToList();

                context.Platforms.AddRange(platforms);
                await context.SaveChangesAsync();
            }

            // 2. Seed the 20 Candidates (3 Presidents, 3 Vice Presidents, 14 Senators)
            if (!await context.Candidates.AnyAsync())
            {
                var tagMap = await context.Platforms.ToDictionaryAsync(p => p.Name);

                List<CandidatePlatform> MapTags(params string[] names) =>
                    names.Where(tagMap.ContainsKey)
                         .Select(n => new CandidatePlatform { PlatformId = tagMap[n].Id })
                         .ToList();

                var candidates = new List<Candidate>
                {
                    // --- PRESIDENTS (3) ---
                    new Candidate
                    {
                        FullName = "Maria Santos",
                        Position = Position.President,
                        Party = "Bagong Bayan",
                        PhotoUrl = "",
                        Bio = "Three-term legislator championing automated public budget tracking, vocational-technical scholarships for senior high graduates, and MSME tax simplification across regional hubs.",
                        IsWinner = true,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/maria-santos",
                        VerifiedOn = new DateTime(2026, 12, 1),
                        CandidatePlatforms = MapTags("Anti-Corruption", "Education", "MSME", "Taxation"),
                        Promises = new List<Promise>
                        {
                            new Promise { Description = "Expand public college scholarship grants nationwide", Status = PromiseStatus.Fulfilled },
                            new Promise { Description = "Modernize barangay primary care clinics", Status = PromiseStatus.InProgress }
                        }
                    },
                    new Candidate
                    {
                        FullName = "Ethan Benares",
                        Position = Position.President,
                        Party = "Civic Coalition",
                        PhotoUrl = "",
                        Bio = "Former regional governor focused on inter-island digital infrastructure, port logistics reform, and transparent local government fiscal autonomy.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "DismissedOrAcquitted",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/ethan-benares",
                        VerifiedOn = new DateTime(2026, 11, 20),
                        CandidatePlatforms = MapTags("Digital Governance", "Economy", "Infrastructure", "Transportation"),
                        Promises = new List<Promise>
                        {
                            new Promise { Description = "Build fiber backbone for all 82 provinces", Status = PromiseStatus.Pending }
                        }
                    },
                    new Candidate
                    {
                        FullName = "Isabel Corpuz",
                        Position = Position.President,
                        Party = "Partido Progresibo",
                        PhotoUrl = "",
                        Bio = "Public health economist advocating universal primary healthcare coverage, agricultural cold-chain subsidies, and climate-resilient flood basins.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Agriculture", "Disaster Preparedness", "Food Security", "Healthcare")
                    },

                    // --- VICE PRESIDENTS (3) ---
                    new Candidate
                    {
                        FullName = "Ana Dela Cruz",
                        Position = Position.VicePresident,
                        Party = "Bagong Bayan",
                        PhotoUrl = "",
                        Bio = "Former municipal health director advocating universal rural clinic access, expanded public teacher stipends, and open-data procurement across local government units.",
                        IsWinner = true,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/ana-delacruz",
                        VerifiedOn = new DateTime(2026, 11, 28),
                        CandidatePlatforms = MapTags("Anti-Corruption", "Digital Governance", "Education", "Healthcare"),
                        Promises = new List<Promise>
                        {
                            new Promise { Description = "Establish 24/7 urgent care clinics in every district", Status = PromiseStatus.InProgress }
                        }
                    },
                    new Candidate
                    {
                        FullName = "Ramon Villanueva",
                        Position = Position.VicePresident,
                        Party = "Partido Progresibo",
                        PhotoUrl = "",
                        Bio = "Economist and former trade undersecretary advocating agricultural value-chain modernization, MSME credit guarantees, and export competitiveness.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Agriculture", "Economy", "Food Security", "MSME")
                    },
                    new Candidate
                    {
                        FullName = "Tomas Evangelista",
                        Position = Position.VicePresident,
                        Party = "Independent",
                        PhotoUrl = "",
                        Bio = "Constitutional lawyer pushing for freedom-of-information legislation, faster judicial digitization, and civil service meritocracy.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/tomas-evangelista",
                        VerifiedOn = new DateTime(2026, 11, 26),
                        CandidatePlatforms = MapTags("Anti-Corruption", "Digital Governance", "Foreign Policy", "Justice Reform")
                    },

                    // --- SENATORS (14) ---
                    new Candidate
                    {
                        FullName = "Bianca Lim",
                        Position = Position.Senator,
                        Party = "Green Alliance",
                        PhotoUrl = "",
                        Bio = "Marine biologist and coastal conservation advocate supporting fisherfolk cooperatives, mangrove restoration, and blue-economy jobs.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/bianca-lim",
                        VerifiedOn = new DateTime(2026, 11, 29),
                        CandidatePlatforms = MapTags("Environment", "Fisheries", "Food Security", "Tourism")
                    },
                    new Candidate
                    {
                        FullName = "Carlos Bautista",
                        Position = Position.Senator,
                        Party = "Green Alliance",
                        PhotoUrl = "",
                        Bio = "Environmental engineer and climate resilience planner focused on urban flood-control infrastructure, watershed reforestation, and renewable micro-grids.",
                        IsWinner = true,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/carlos-bautista",
                        VerifiedOn = new DateTime(2026, 11, 25),
                        CandidatePlatforms = MapTags("Disaster Preparedness", "Energy", "Environment", "Infrastructure"),
                        Promises = new List<Promise>
                        {
                            new Promise { Description = "Pass National Watershed Protection Act", Status = PromiseStatus.Fulfilled }
                        }
                    },
                    new Candidate
                    {
                        FullName = "Clarissa Aquino",
                        Position = Position.Senator,
                        Party = "Bagong Bayan",
                        PhotoUrl = "",
                        Bio = "Public school superintendent pushing for classroom modernization, early literacy intervention, and public teacher mental health support.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/clarissa-aquino",
                        VerifiedOn = new DateTime(2026, 11, 29),
                        CandidatePlatforms = MapTags("Education", "Mental Health", "Youth")
                    },
                    new Candidate
                    {
                        FullName = "Daniel Soriano",
                        Position = Position.Senator,
                        Party = "Independent",
                        PhotoUrl = "",
                        Bio = "Public finance auditor focused on open procurement portals, real-time infrastructure tracking, and anti-ghost-project safeguards.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Anti-Corruption", "Digital Governance", "Infrastructure", "Taxation")
                    },
                    new Candidate
                    {
                        FullName = "Enrique Morales",
                        Position = Position.Senator,
                        Party = "Green Alliance",
                        PhotoUrl = "",
                        Bio = "Renewable energy engineer championing community solar cooperatives, grid modernization, and lower rural electricity costs.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Energy", "Environment", "Infrastructure", "Science and Technology")
                    },
                    new Candidate
                    {
                        FullName = "Gabriel Velasco",
                        Position = Position.Senator,
                        Party = "Independent",
                        PhotoUrl = "",
                        Bio = "Hospital administrator advocating PhilHealth primary care expansion, transparent hospital procurement, and generic drug pricing.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/gabriel-velasco",
                        VerifiedOn = new DateTime(2026, 11, 26),
                        CandidatePlatforms = MapTags("Anti-Corruption", "Healthcare", "Senior Citizens", "Social Welfare")
                    },
                    new Candidate
                    {
                        FullName = "Liza Mendoza",
                        Position = Position.Senator,
                        Party = "Independent",
                        PhotoUrl = "",
                        Bio = "Labor lawyer and consumer advocate pushing for portable healthcare benefits for gig workers, lower electricity transmission rates, and FOI legislation.",
                        IsWinner = true,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Anti-Corruption", "Healthcare", "Jobs and Labor", "Migrant Workers"),
                        Promises = new List<Promise>
                        {
                            new Promise { Description = "Mandate public disclosure of power supply agreements", Status = PromiseStatus.Pending }
                        }
                    },
                    new Candidate
                    {
                        FullName = "Mateo Navarro",
                        Position = Position.Senator,
                        Party = "Civic Coalition",
                        PhotoUrl = "",
                        Bio = "Urban transport planner advocating bus rapid transit corridors, commuter rail expansion, and pedestrian-first city design.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Environment", "Housing", "Infrastructure", "Transportation")
                    },
                    new Candidate
                    {
                        FullName = "Patricia Gomez",
                        Position = Position.Senator,
                        Party = "Independent",
                        PhotoUrl = "",
                        Bio = "Constitutional law professor advocating judicial digitization, legal aid expansion, and faster public-interest litigation.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/patricia-gomez",
                        VerifiedOn = new DateTime(2026, 11, 30),
                        CandidatePlatforms = MapTags("Education", "Indigenous Peoples", "Justice Reform", "Women and Children")
                    },
                    new Candidate
                    {
                        FullName = "Rafael Pascual",
                        Position = Position.Senator,
                        Party = "Partido Progresibo",
                        PhotoUrl = "",
                        Bio = "Small-business federation leader focused on zero-red-tape local business permits, digital invoicing, and micro-enterprise credit.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Digital Governance", "Economy", "Jobs and Labor", "MSME", "Taxation")
                    },
                    new Candidate
                    {
                        FullName = "Sofia Castillo",
                        Position = Position.Senator,
                        Party = "Bagong Bayan",
                        PhotoUrl = "",
                        Bio = "Pediatrician and nutrition policy researcher pushing for nationwide school feeding programs and maternal-infant nutrition clinics.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/sofia-castillo",
                        VerifiedOn = new DateTime(2026, 11, 27),
                        CandidatePlatforms = MapTags("Education", "Food Security", "Healthcare", "Women and Children", "Youth")
                    },
                    new Candidate
                    {
                        FullName = "Teresita Ramos",
                        Position = Position.Senator,
                        Party = "Civic Coalition",
                        PhotoUrl = "",
                        Bio = "Rural cooperative director advocating crop insurance, cold-chain storage, and farm-to-market roads for smallholder farmers.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Agriculture", "Food Security", "Infrastructure", "Social Welfare")
                    },
                    new Candidate
                    {
                        FullName = "Victor Alcantara",
                        Position = Position.Senator,
                        Party = "Partido Progresibo",
                        PhotoUrl = "",
                        Bio = "Cybersecurity policy advisor advocating citizen data privacy protections, open-source e-governance, and digital literacy.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "ReviewedNoCaseFound",
                        IntegritySourceUrl = "https://sb.judiciary.gov.ph/dockets/victor-alcantara",
                        VerifiedOn = new DateTime(2026, 11, 29),
                        CandidatePlatforms = MapTags("Digital Governance", "Education", "Peace and Order", "Science and Technology")
                    },
                    new Candidate
                    {
                        FullName = "Zenaida Cruz",
                        Position = Position.Senator,
                        Party = "Independent",
                        PhotoUrl = "",
                        Bio = "Community health nurse and disaster response coordinator supporting barangay emergency clinics and resilient evacuation centers.",
                        IsWinner = false,
                        IsDeleted = false,
                        IntegrityStatus = "NotYetReviewed",
                        CandidatePlatforms = MapTags("Disaster Preparedness", "Healthcare", "Housing", "Social Welfare")
                    }
                };

                context.Candidates.AddRange(candidates);
                await context.SaveChangesAsync();
            }
        }
    }
}