using MatchATician.Models;
using Microsoft.EntityFrameworkCore;

namespace MatchATician.Data
{
    public static class SeedData
    {
        private const string CandidatesSeededKey = "Seed:CandidatesV1Completed";

        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            // 1. Seed the 29 Advocacy Tags (Platforms) from prototype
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

                var existingPlatformNames = await context.Platforms.Select(platform => platform.Name).ToListAsync();
                var missingPlatforms = platformNames
                    .Where(name => !existingPlatformNames.Contains(name, StringComparer.OrdinalIgnoreCase))
                    .Select(name => new Platform { Name = name });

                context.Platforms.AddRange(missingPlatforms);
                await context.SaveChangesAsync();
            }

            // 2. Seed sample candidates once so admin/DB deletions are not re-inserted on restart.
            {
                var alreadySeeded = await context.SystemSettings
                    .AnyAsync(s => s.Key == CandidatesSeededKey && s.Value == "true");

                var hasAnyCandidates = await context.Candidates.AnyAsync();
                if (alreadySeeded || hasAnyCandidates)
                {
                    if (!alreadySeeded && hasAnyCandidates)
                    {
                        context.SystemSettings.Add(new SystemSetting
                        {
                            Key = CandidatesSeededKey,
                            Value = "true"
                        });
                        await context.SaveChangesAsync();
                    }

                    return;
                }

                var tagMap = await context.Platforms.ToDictionaryAsync(p => p.Name);

                List<CandidatePlatform> MapTags(params string[] names) =>
                    names.Where(tagMap.ContainsKey)
                         .Select(n => new CandidatePlatform { PlatformId = tagMap[n].Id })
                         .ToList();

                var candidates = new List<Candidate>
                {
                    // --- PRESIDENTS (5) ---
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
                    new Candidate { FullName = "Noah Reyes", Position = Position.President, Party = "Civic Coalition", PhotoUrl = "", Bio = "Public administrator focused on accountable local services, resilient infrastructure, and practical economic opportunity for regional communities.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Anti-Corruption", "Economy", "Infrastructure", "Jobs and Labor") },
                    new Candidate { FullName = "Leila Fernandez", Position = Position.President, Party = "Partido Progresibo", PhotoUrl = "", Bio = "Community health advocate prioritizing accessible primary care, inclusive education, and climate-ready public services.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Education", "Environment", "Healthcare", "Social Welfare") },

                    // --- VICE PRESIDENTS (5) ---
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
                    new Candidate { FullName = "Maya Santiago", Position = Position.VicePresident, Party = "Green Alliance", PhotoUrl = "", Bio = "Former provincial executive advocating disaster-ready communities, stronger public schools, and accessible rural health services.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Disaster Preparedness", "Education", "Healthcare", "Social Welfare") },
                    new Candidate { FullName = "Emilio Cruz", Position = Position.VicePresident, Party = "Civic Coalition", PhotoUrl = "", Bio = "Former public finance official focused on transparent procurement, small business growth, and modern digital government.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Anti-Corruption", "Digital Governance", "Economy", "MSME") },

                    // --- SENATORS (20) ---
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
                    },
                    new Candidate { FullName = "Alicia Mercado", Position = Position.Senator, Party = "Bagong Bayan", PhotoUrl = "", Bio = "Public school principal supporting early literacy, teacher development, and accessible digital learning resources.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Education", "Science and Technology", "Youth") },
                    new Candidate { FullName = "Benjamin Flores", Position = Position.Senator, Party = "Civic Coalition", PhotoUrl = "", Bio = "Small-enterprise advocate focused on fair access to credit, simpler permits, and stable regional jobs.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Economy", "Jobs and Labor", "MSME", "Taxation") },
                    new Candidate { FullName = "Cecilia Tan", Position = Position.Senator, Party = "Partido Progresibo", PhotoUrl = "", Bio = "Rural physician advocating stronger primary care, affordable medicines, and improved mental health services.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Healthcare", "Mental Health", "Social Welfare") },
                    new Candidate { FullName = "Dario Mendoza", Position = Position.Senator, Party = "Green Alliance", PhotoUrl = "", Bio = "Coastal resource manager supporting sustainable fisheries, marine protection, and climate resilience for island communities.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Disaster Preparedness", "Environment", "Fisheries") },
                    new Candidate { FullName = "Elena Rivera", Position = Position.Senator, Party = "Independent", PhotoUrl = "", Bio = "Legal aid organizer focused on accessible justice, public integrity, and protections for migrant workers.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Anti-Corruption", "Justice Reform", "Migrant Workers") },
                    new Candidate { FullName = "Francisco Uy", Position = Position.Senator, Party = "Partido Progresibo", PhotoUrl = "", Bio = "Transport planner promoting reliable public transit, safer streets, and lower-emission city mobility.", IntegrityStatus = "NotYetReviewed", CandidatePlatforms = MapTags("Environment", "Infrastructure", "Transportation") }
                };

                context.Candidates.AddRange(candidates);
                await context.SaveChangesAsync();

                // Prototype dossier examples used by the profile modal.
                var credentialSeeds = new[]
                {
                    (Candidate: "Maria Santos", Title: "Principal Sponsor, Open Budget Portal Act", Source: "https://example.gov.ph/ra-11902", Verified: new DateTime(2026, 10, 5)),
                    (Candidate: "Ethan Benares", Title: "Chair, Regional Infrastructure Council (2020–2024)", Source: "https://example.gov.ph/ric-2024", Verified: new DateTime(2026, 9, 14)),
                    (Candidate: "Isabel Corpuz", Title: "Lead Author, National Primary Care Framework", Source: "https://example.gov.ph/doh-2023", Verified: new DateTime(2026, 8, 22)),
                    (Candidate: "Ana Dela Cruz", Title: "Authored Municipal Maternal Health Ordinance", Source: "https://example.gov.ph/ord-14", Verified: new DateTime(2026, 10, 12)),
                    (Candidate: "Carlos Bautista", Title: "Lead Planner, Metro Flood Basin Masterplan", Source: "https://example.gov.ph/dpwh-audit", Verified: new DateTime(2026, 9, 28)),
                    (Candidate: "Liza Mendoza", Title: "Co-Author, Freelance Workers Protection Bill", Source: "https://example.gov.ph/sb-1810", Verified: new DateTime(2026, 10, 14))
                };

                var credentialCandidateNames = credentialSeeds.Select(seed => seed.Candidate).Distinct().ToArray();
                var credentialCandidateIds = await context.Candidates
                    .Where(candidate => credentialCandidateNames.Contains(candidate.FullName))
                    .ToDictionaryAsync(candidate => candidate.FullName, candidate => candidate.Id);

                foreach (var seed in credentialSeeds)
                {
                    if (!credentialCandidateIds.TryGetValue(seed.Candidate, out var candidateId))
                    {
                        continue;
                    }

                    context.Credentials.Add(new Credential
                    {
                        CandidateId = candidateId,
                        Title = seed.Title,
                        SourceUrl = seed.Source,
                        VerifiedOn = seed.Verified
                    });
                }

                var promiseSources = new Dictionary<string, (string Source, string? Evidence, DateTime? StatusDate)>
                {
                    ["Expand public college scholarship grants nationwide"] = ("https://example.gov.ph/manifesto-santos-1", "https://example.gov.ph/ched-report", new DateTime(2026, 11, 10)),
                    ["Modernize barangay primary care clinics"] = ("https://example.gov.ph/manifesto-santos-2", "https://example.gov.ph/doh-update", new DateTime(2026, 11, 18)),
                    ["Build fiber backbone for all 82 provinces"] = ("https://example.gov.ph/manifesto-benares-1", null, null),
                    ["Establish 24/7 urgent care clinics in every district"] = ("https://example.gov.ph/manifesto-delacruz-1", "https://example.gov.ph/tracker", new DateTime(2026, 11, 2))
                };

                var promises = await context.Promises
                    .Where(promise => promiseSources.Keys.Contains(promise.Description))
                    .ToListAsync();
                foreach (var promise in promises)
                {
                    var metadata = promiseSources[promise.Description];
                    promise.SourceUrl ??= metadata.Source;
                    promise.EvidenceUrl ??= metadata.Evidence;
                    promise.StatusDate ??= metadata.StatusDate;
                }

                context.SystemSettings.Add(new SystemSetting
                {
                    Key = CandidatesSeededKey,
                    Value = "true"
                });

                await context.SaveChangesAsync();
            }
        }
    }
}