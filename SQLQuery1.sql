DELETE FROM dbo.CandidatePlatforms WHERE CandidateId IN (SELECT Id FROM dbo.Candidates WHERE IsDeleted = 1);
DELETE FROM dbo.Credentials        WHERE CandidateId IN (SELECT Id FROM dbo.Candidates WHERE IsDeleted = 1);
DELETE FROM dbo.Promises           WHERE CandidateId IN (SELECT Id FROM dbo.Candidates WHERE IsDeleted = 1);
DELETE FROM dbo.SlatePicks         WHERE CandidateId IN (SELECT Id FROM dbo.Candidates WHERE IsDeleted = 1);
DELETE FROM dbo.VoterFeedbacks     WHERE CandidateId IN (SELECT Id FROM dbo.Candidates WHERE IsDeleted = 1);
DELETE FROM dbo.Candidates         WHERE IsDeleted = 1;
