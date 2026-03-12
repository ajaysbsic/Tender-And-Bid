SET NOCOUNT ON;

DECLARE @AdminEmail NVARCHAR(255) = 'admin@tabms.local';
DECLARE @AdminId UNIQUEIDENTIFIER;

SELECT @AdminId = Id FROM Users WHERE Email = @AdminEmail;

IF @AdminId IS NULL
BEGIN
    RAISERROR('Admin user not found.', 16, 1);
    RETURN;
END;

BEGIN TRY
    BEGIN TRANSACTION;

    -- Domain/workflow data
    DELETE FROM ScoringFactors;
    DELETE FROM BidDecisions;

    DELETE FROM MitigationActions;
    DELETE FROM RiskFactors;
    DELETE FROM RiskAssessments;

    DELETE FROM CostBreakdowns;
    DELETE FROM CostSheets;

    DELETE FROM Deviations;
    DELETE FROM ComplianceAssessments;

    DELETE FROM TenderSimilarities;
    DELETE FROM Timelines;

    DELETE FROM Clauses;
    DELETE FROM DocumentMetadata;
    DELETE FROM Documents;

    DELETE FROM TenderAnalyses;
    DELETE FROM Tenders;

    -- AI/control-plane runtime data
    DELETE FROM AIDecisionLogs;
    DELETE FROM PromptVersions;
    DELETE FROM PromptTemplates;
    DELETE FROM RuleDefinitions;
    DELETE FROM FeatureFlags;
    DELETE FROM AuditLogs;

    -- Auth cleanup: keep only admin
    DELETE FROM RefreshTokens WHERE UserId <> @AdminId OR UserId IS NULL;

    DELETE FROM UserRoles WHERE UserId <> @AdminId;
    DELETE FROM Users WHERE Id <> @AdminId;

    DELETE FROM Roles
    WHERE Id NOT IN (
        SELECT DISTINCT RoleId FROM UserRoles WHERE UserId = @AdminId
    );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

SELECT 'Users' AS tbl, COUNT(*) AS cnt FROM Users
UNION SELECT 'Tenders', COUNT(*) FROM Tenders
UNION SELECT 'Documents', COUNT(*) FROM Documents
UNION SELECT 'TenderAnalyses', COUNT(*) FROM TenderAnalyses
UNION SELECT 'UserRoles', COUNT(*) FROM UserRoles
UNION SELECT 'Roles', COUNT(*) FROM Roles
UNION SELECT 'FeatureFlags', COUNT(*) FROM FeatureFlags;
