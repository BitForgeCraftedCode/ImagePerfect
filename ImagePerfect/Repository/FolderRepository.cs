using Dapper;
using ImagePerfect.Helpers;
using ImagePerfect.Models;
using ImagePerfect.Repository.IRepository;
using MySqlConnector;
using Serilog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace ImagePerfect.Repository
{
    public class FolderRepository : Repository<Folder>, IFolderRepository
    {
        private readonly MySqlConnection _connection;

        public FolderRepository(MySqlConnection db) : base(db) 
        {
            _connection = db;
        }
        //any Folder model specific database methods here
        public async Task<Folder?> GetRootFolder()
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string sql1 = @"SELECT * FROM folders WHERE IsRoot = 1";
            Folder? rootFolder = await _connection.QuerySingleOrDefaultAsync<Folder>(sql1, transaction: txn);
            string sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders
	                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
	                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.IsRoot = 1;";
            if (rootFolder != null) 
            { 
                List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, transaction: txn)).ToList();
                rootFolder.Tags = tags;
            }
            await txn.CommitAsync();
            return rootFolder;
        }
        public async Task<bool> AddFolderCsv(string filePath)
        {
            int rowsEffected = 0;
            var bulkLoader = new MySqlBulkLoader(_connection)
            {
                FileName = filePath,
                TableName = "folders",
                CharacterSet = "UTF8",
                NumberOfLinesToSkip = 1,
                FieldTerminator = ",",
                FieldQuotationCharacter = '"',
                FieldQuotationOptional = true,
                Local = true,
            };
            rowsEffected = await bulkLoader.LoadAsync();
            return rowsEffected > 0 ? true : false;
        }

        //Only gets the folders in the path -- the folder itself or any sub directories within each folder are not returned
        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetFoldersInDirectory(string directoryPath, bool ascending)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string regExpString = PathHelper.GetRegExpStringAllFoldersInDirectory(directoryPath);
            string order = ascending ? "ASC" : "DESC";
            string sql1 = $@"SELECT * FROM folders WHERE REGEXP_LIKE(FolderPath, @Pattern) ORDER BY FolderPath {order}, FolderName {order};";
            List<Folder> folders = (await _connection.QueryAsync<Folder>(sql1, new { Pattern = regExpString }, transaction: txn)).ToList();
            string sql2 = $@"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE REGEXP_LIKE(folders.FolderPath, @Pattern) ORDER BY folders.FolderPath {order}, folders.FolderName {order};";
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { Pattern = regExpString }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (folders,tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetFoldersInDirectoryByStartingLetter(string directoryPath, bool ascending, string letter)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string regExpString = PathHelper.GetRegExpStringAllFoldersInDirectory(directoryPath);
            string order = ascending ? "ASC" : "DESC";
            string sql1 = $@"SELECT * FROM folders WHERE REGEXP_LIKE(FolderPath, @Pattern) AND FolderName LIKE @Letter ORDER BY FolderPath {order}, FolderName {order};";
            List<Folder> folders = (await _connection.QueryAsync<Folder>(sql1, new { Pattern = regExpString, Letter = letter + "%" }, transaction: txn)).ToList();
            string sql2 = $@"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE REGEXP_LIKE(folders.FolderPath, @Pattern) AND FolderName LIKE @Letter ORDER BY folders.FolderPath {order}, folders.FolderName {order};";
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { Pattern = regExpString, Letter = letter + "%" }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (folders, tags);
        }

        //get the folder at the path -- only one folder returned
        public async Task<Folder> GetFolderAtDirectory(string directoryPath)
        {
            string sql = "SELECT * FROM folders WHERE FolderPath = @Path";
            Folder folder = await _connection.QuerySingleAsync<Folder>(sql, new { Path = directoryPath });
            return folder;
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersAtRating(int rating, bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string path = PathHelper.FormatPathForLikeOperator(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;
            if (filterInCurrentDirectory)
            {
                sql1 = @"SELECT * FROM folders WHERE FolderRating = @Rating AND FolderPath LIKE @Path ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderRating = @Rating AND FolderPath LIKE @Path ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                sql1 = @"SELECT * FROM folders WHERE FolderRating = @Rating ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderRating = @Rating ORDER BY folders.FolderPath, folders.FolderName;";
            }
            
            List<Folder> allFoldersAtRating = (await _connection.QueryAsync<Folder>(sql1, new { Path = path, Rating = rating }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { Path = path, Rating = rating }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersAtRating,tags);
        }

        /*
            SELECT folders.* FROM folders
	            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
	            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderRating = 0 AND tags.TagName IN ('Vacation','Hiking')
                GROUP BY folders.FolderId HAVING COUNT(DISTINCT tags.TagName) = 2 ORDER BY folders.FolderPath, folders.FolderName;

            -- The JOINs find the tags belonging to each folder. The WHERE clause initially
            -- finds rating 0 folders having either Vacation or Hiking. GROUP BY combines
            -- the matching tag rows back into one row per folder, and HAVING requires that
            -- both distinct tags were found, so only folders tagged with BOTH Vacation
            -- and Hiking are returned.

            NOT EXISTS returns TRUE when the subquery returns no rows, and FALSE when it returns at least one row.

            SELECT folders.* FROM folders
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderRating = 0 AND tags.TagName IN ('Vacation','Hiking')
                AND NOT EXISTS (
                    SELECT 1 FROM folder_tags_join ftjExclude
                    JOIN tags tExclude ON ftjExclude.TagId = tExclude.TagId
                    WHERE ftjExclude.FolderId = folders.FolderId
                    AND tExclude.TagName IN ('RootFolder')
                )
                GROUP BY folders.FolderId HAVING COUNT(DISTINCT tags.TagName) = 2 ORDER BY folders.FolderPath, folders.FolderName;

            -- The JOINs and WHERE clause initially find rating 0 folders having either
            -- Vacation or Hiking. NOT EXISTS removes any folder that also has RootFolder.
            -- GROUP BY/HAVING then requires that both Vacation and Hiking were found, so
            -- the final result contains only rating 0 folders having BOTH Vacation and
            -- Hiking, but NOT RootFolder.

            -- NOT EXISTS checks each folder from the outer query to see if that folder
            -- has a tag matching one of the excluded tags. The subquery independently
            -- searches folder_tags_join/tags for the current folder (ftjExclude.FolderId = folders.FolderId)
            -- If a RootFolder row is found, EXISTS
            -- is TRUE and NOT EXISTS becomes FALSE, so that folder is excluded. If no
            -- RootFolder row is found, EXISTS is FALSE and NOT EXISTS becomes TRUE, so
            -- the folder is kept.

            Note: for sql2 i should just fetch tags for the folders found in the first query -- will have to apply that on all methods
         */
        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithRatingAndTagExcludingTag(int rating, List<string>? tagNames, List<string>? tagNamesExclude, bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string path = PathHelper.FormatPathForLikeOperator(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;

            int requiredCount = tagNames?.Count ?? 0;

            if (filterInCurrentDirectory)
            {
                //includeTags and excludeTags
                if (requiredCount > 0 && tagNamesExclude?.Count > 0)
                {
                    sql1 = $@"SELECT folders.* FROM folders
                    JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                    JOIN tags ON folder_tags_join.TagId = tags.TagId 
                    WHERE folders.FolderRating = @rating 
                    AND tags.TagName IN @tagNames 
                    AND folders.FolderPath LIKE @path
                    AND NOT EXISTS (
                        SELECT 1 FROM folder_tags_join ftjExclude
                        JOIN tags tExclude ON ftjExclude.TagId = tExclude.TagId
                        WHERE ftjExclude.FolderId = folders.FolderId
                        AND tExclude.TagName IN @tagNamesExclude
                    )
                    GROUP BY folders.FolderId 
                    HAVING COUNT(DISTINCT tags.TagName) = @requiredCount 
                    ORDER BY folders.FolderPath, folders.FolderName;";
                }
                //includeTags only
                else if (requiredCount > 0)
                {
                    sql1 = $@"SELECT folders.* FROM folders
                    JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                    JOIN tags ON folder_tags_join.TagId = tags.TagId 
                    WHERE folders.FolderRating = @rating 
                    AND tags.TagName IN @tagNames 
                    AND folders.FolderPath LIKE @path
                    GROUP BY folders.FolderId 
                    HAVING COUNT(DISTINCT tags.TagName) = @requiredCount 
                    ORDER BY folders.FolderPath, folders.FolderName;";
                }
                //excludeTags only -- Example: Rating 10 and Not RootFolder
                else
                {
                    sql1 = $@"SELECT folders.* FROM folders
                    WHERE folders.FolderRating = @rating 
                    AND folders.FolderPath LIKE @path
                    AND NOT EXISTS (
                        SELECT 1 FROM folder_tags_join ftjExclude
                        JOIN tags tExclude ON ftjExclude.TagId = tExclude.TagId
                        WHERE ftjExclude.FolderId = folders.FolderId
                        AND tExclude.TagName IN @tagNamesExclude
                    )
                    ORDER BY folders.FolderPath, folders.FolderName;";
                }

                sql2 = $@"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                JOIN tags ON folder_tags_join.TagId = tags.TagId 
                WHERE folders.FolderRating = @rating 
                AND folders.FolderPath LIKE @path 
                ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                if (requiredCount > 0 && tagNamesExclude?.Count > 0)
                {
                    sql1 = $@"SELECT folders.* FROM folders
                    JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                    JOIN tags ON folder_tags_join.TagId = tags.TagId 
                    WHERE folders.FolderRating = @rating 
                    AND tags.TagName IN @tagNames
                    AND NOT EXISTS (
                        SELECT 1 FROM folder_tags_join ftjExclude
                        JOIN tags tExclude ON ftjExclude.TagId = tExclude.TagId
                        WHERE ftjExclude.FolderId = folders.FolderId
                        AND tExclude.TagName IN @tagNamesExclude
                    )
                    GROUP BY folders.FolderId 
                    HAVING COUNT(DISTINCT tags.TagName) = @requiredCount 
                    ORDER BY folders.FolderPath, folders.FolderName;";
                }
                else if (requiredCount > 0)
                {
                    sql1 = $@"SELECT folders.* FROM folders
                    JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                    JOIN tags ON folder_tags_join.TagId = tags.TagId 
                    WHERE folders.FolderRating = @rating 
                    AND tags.TagName IN @tagNames
                    GROUP BY folders.FolderId 
                    HAVING COUNT(DISTINCT tags.TagName) = @requiredCount 
                    ORDER BY folders.FolderPath, folders.FolderName;";
                }
                else
                {
                    sql1 = $@"SELECT folders.* FROM folders
                    WHERE folders.FolderRating = @rating 
                    AND NOT EXISTS (
                        SELECT 1 FROM folder_tags_join ftjExclude
                        JOIN tags tExclude ON ftjExclude.TagId = tExclude.TagId
                        WHERE ftjExclude.FolderId = folders.FolderId
                        AND tExclude.TagName IN @tagNamesExclude
                    )
                    ORDER BY folders.FolderPath, folders.FolderName;";
                }

                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                JOIN tags ON folder_tags_join.TagId = tags.TagId 
                WHERE folders.FolderRating = @rating 
                ORDER BY folders.FolderPath, folders.FolderName;";
            }

            List<Folder> allFoldersWithRatingAndTag = (await _connection.QueryAsync<Folder>(
                sql1,
                new { path, rating, tagNames, tagNamesExclude, requiredCount },
                transaction: txn)).ToList();

            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(
                sql2,
                new { path, rating, tagNames, tagNamesExclude, requiredCount },
                transaction: txn)).ToList();

            await txn.CommitAsync();

            return (allFoldersWithRatingAndTag, tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithNoImportedImages(bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string path = PathHelper.FormatPathForLikeOperator(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;
            if (filterInCurrentDirectory) 
            {
                sql1 = @"SELECT * FROM folders WHERE AreImagesImported = false AND HasFiles = true AND FolderPath LIKE @path ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.AreImagesImported = false AND FolderPath LIKE @path ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                sql1 = @"SELECT * FROM folders WHERE AreImagesImported = false AND HasFiles = true ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.AreImagesImported = false ORDER BY folders.FolderPath, folders.FolderName;";
            }

            List<Folder> allFoldersWithNoImportedImages = (await _connection.QueryAsync<Folder>(sql1, new { path }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { path }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersWithNoImportedImages, tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithMetadataNotScanned(bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string path = PathHelper.FormatPathForLikeOperator(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;
            if (filterInCurrentDirectory)
            {
                sql1 = @"SELECT * FROM folders WHERE FolderContentMetaDataScanned = false AND HasFiles = true AND AreImagesImported = true AND FolderPath LIKE @path ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderContentMetaDataScanned = false AND FolderPath LIKE @path ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                sql1 = @"SELECT * FROM folders WHERE FolderContentMetaDataScanned = false AND HasFiles = true AND AreImagesImported = true ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderContentMetaDataScanned = false ORDER BY folders.FolderPath, folders.FolderName;";
            }

            List<Folder> allFoldersWithMetadataNotScanned = (await _connection.QueryAsync<Folder>(sql1, new { path }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { path }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersWithMetadataNotScanned, tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithoutCovers(bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string path = PathHelper.FormatPathForLikeOperator(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;
            if (filterInCurrentDirectory)
            {
                sql1 = @"SELECT * FROM folders WHERE AreImagesImported = true AND HasFiles = true AND CoverImagePath = '' AND FolderPath LIKE @path ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.AreImagesImported = true AND folders.CoverImagePath = '' AND FolderPath LIKE @path ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                sql1 = @"SELECT * FROM folders WHERE AreImagesImported = true AND HasFiles = true AND CoverImagePath = '' ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.AreImagesImported = true AND folders.CoverImagePath = '' ORDER BY folders.FolderPath, folders.FolderName;";
            }

            List<Folder> allFoldersWithoutCovers = (await _connection.QueryAsync<Folder>(sql1, new { path }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { path }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersWithoutCovers, tags);
        }
        
        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithTags(List<string> tagNames, bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string path = PathHelper.FormatPathForLikeOperator(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;

            int requiredCount = tagNames.Count;

            if (filterInCurrentDirectory)
            {
                sql1 = @"SELECT folders.* FROM folders
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE tags.TagName IN @tagNames AND FolderPath LIKE @path 
                            GROUP BY folders.FolderId HAVING COUNT(DISTINCT tags.TagName) = @requiredCount ORDER BY folders.FolderPath, folders.FolderName;";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE FolderPath LIKE @path ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                sql1 = @"SELECT folders.* FROM folders
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                            JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE tags.TagName IN @tagNames 
                            GROUP BY folders.FolderId HAVING COUNT(DISTINCT tags.TagName) = @requiredCount ORDER BY folders.FolderPath, folders.FolderName;";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders
                            JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                            JOIN tags ON folder_tags_join.TagId = tags.TagId ORDER BY folders.FolderPath, folders.FolderName;";
            }

            List<Folder> allFoldersWithTag = (await _connection.QueryAsync<Folder>(sql1, new { path, tagNames, requiredCount }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { path }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersWithTag, tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithDescriptionText(string text, bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string regExpString = PathHelper.GetRegExpStringAllFoldersInDirectory(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;
            if (filterInCurrentDirectory)
            {
                sql1 = @"SELECT * FROM folders WHERE REGEXP_LIKE(FolderPath, @Pattern) AND (FolderName LIKE CONCAT('%', @Text, '%') OR FolderDescription LIKE CONCAT('%', @Text, '%')) ORDER BY FolderPath, FolderName;";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders 
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId 
                JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE REGEXP_LIKE(folders.FolderPath, @Pattern) ORDER BY folders.FolderPath, folders.FolderName;";
            }
            else
            {
                sql1 = @"SELECT * FROM folders WHERE (FolderName LIKE CONCAT('%', @Text, '%') OR FolderDescription LIKE CONCAT('%', @Text, '%')) ORDER BY FolderPath, FolderName";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders
                        JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                        JOIN tags ON folder_tags_join.TagId = tags.TagId ORDER BY folders.FolderPath, folders.FolderName;";
            }

            List<Folder> allFoldersWithDescriptionText = (await _connection.QueryAsync<Folder>(sql1, new { Pattern = regExpString, Text = text }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { Pattern = regExpString }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersWithDescriptionText, tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithDescriptionTextAndTags(string text, List<string> tagNames, bool filterInCurrentDirectory, string currentDirectory)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string regExpString = PathHelper.GetRegExpStringAllFoldersInDirectory(currentDirectory);
            string sql1 = string.Empty;
            string sql2 = string.Empty;
            int requiredCount = tagNames.Count;
            
            
            if (filterInCurrentDirectory)
            {
                sql1 = @"SELECT folders.* FROM folders
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                JOIN tags ON folder_tags_join.TagId = tags.TagId
                WHERE
                    REGEXP_LIKE(FolderPath, @Pattern)
                    AND (FolderName LIKE CONCAT('%', @Text, '%') OR FolderDescription LIKE CONCAT('%', @Text, '%'))
                    AND tags.TagName IN @tagNames
                GROUP BY folders.FolderId HAVING COUNT(DISTINCT tags.TagName) = @requiredCount ORDER BY folders.FolderPath, folders.FolderName;
                ";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId
                FROM folders
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                JOIN tags ON folder_tags_join.TagId = tags.TagId
                WHERE
                    REGEXP_LIKE(FolderPath, @Pattern)
                    AND (FolderName LIKE CONCAT('%', @Text, '%') OR FolderDescription LIKE CONCAT('%', @Text, '%'))
                ORDER BY folders.FolderPath, folders.FolderName;
                ";
            }
            else
            {
                sql1 = @"SELECT folders.* FROM folders
                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                JOIN tags ON folder_tags_join.TagId = tags.TagId
                WHERE
                    (FolderName LIKE CONCAT('%', @Text, '%') OR FolderDescription LIKE CONCAT('%', @Text, '%'))
                    AND tags.TagName IN @tagNames 
                GROUP BY folders.FolderId HAVING COUNT(DISTINCT tags.TagName) = @requiredCount ORDER BY folders.FolderPath, folders.FolderName;
                ";
                sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId 
                    FROM folders
                    JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                    JOIN tags ON folder_tags_join.TagId = tags.TagId 
                    WHERE
                        (FolderName LIKE CONCAT('%', @Text, '%') OR FolderDescription LIKE CONCAT('%', @Text, '%'))
                    ORDER BY folders.FolderPath, folders.FolderName;
                ";
            }
            
            List<Folder> allFoldersWithDescriptionTextAndTags = (await _connection.QueryAsync<Folder>(sql1, new { Pattern = regExpString, Text = text, tagNames, requiredCount }, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, new { Pattern = regExpString, Text = text }, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFoldersWithDescriptionTextAndTags, tags);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFavoriteFolders()
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string sql1 = @"SELECT * FROM folders WHERE FolderId IN (SELECT FolderId FROM folder_saved_favorites) ORDER BY FolderPath, FolderName";
            string sql2 = @"SELECT tags.TagId, tags.TagName, folders.FolderId FROM folders
                                JOIN folder_tags_join ON folder_tags_join.FolderId = folders.FolderId
                                JOIN tags ON folder_tags_join.TagId = tags.TagId WHERE folders.FolderId IN (SELECT folder_saved_favorites.FolderId FROM folder_saved_favorites) ORDER BY FolderPath, FolderName";
            List<Folder> allFavoriteFolders = (await _connection.QueryAsync<Folder>(sql1, transaction: txn)).ToList();
            List<FolderTag> tags = (await _connection.QueryAsync<FolderTag>(sql2, transaction: txn)).ToList();
            await txn.CommitAsync();
            return (allFavoriteFolders, tags);
        }

        //gets the folder itself as well as all folders and subfolders within. 
        //the entire directory tree of the path
        public async Task<List<Folder>> GetDirectoryTree(string directoryPath)
        {
            string regExpString = PathHelper.GetRegExpStringDirectoryTree(directoryPath);
            string sql = @"SELECT * FROM folders WHERE REGEXP_LIKE(FolderPath, @Pattern) ORDER BY FolderName;";
            List<Folder> folders = (await _connection.QueryAsync<Folder>(sql, new { Pattern = regExpString })).ToList();
            return folders;
        }

        public async Task<bool> AddCoverImage(string coverImagePath, int folderId)
        {
            if (string.IsNullOrWhiteSpace(coverImagePath))
            {
                return false;
            }

            const string updateSql = @"UPDATE folders SET CoverImagePath = @coverImagePath WHERE FolderId = @folderId";
            const string readBackSql = @"SELECT CoverImagePath FROM folders WHERE FolderId = @folderId";

            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            await _connection.ExecuteAsync(updateSql, new { coverImagePath, folderId }, transaction: txn);

            string? storedCoverImagePath = await _connection.QuerySingleOrDefaultAsync<string?>(
                readBackSql,
                new { folderId },
                transaction: txn);

            if (!string.Equals(storedCoverImagePath, coverImagePath, StringComparison.Ordinal))
            {
                await txn.RollbackAsync();
                return false;
            }

            await txn.CommitAsync();
            return true;
        }

        public async Task<bool> UpdateFolderRating(int folderId, int rating)
        {
            const string updateSql = @"UPDATE folders SET FolderRating = @rating WHERE FolderId = @folderId";
            const string existsSql = @"SELECT EXISTS(SELECT 1 FROM folders WHERE FolderId = @folderId)";

            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            await _connection.ExecuteAsync(updateSql, new { folderId, rating }, transaction: txn);
            bool folderExists = await _connection.ExecuteScalarAsync<bool>(existsSql, new { folderId }, transaction: txn);
            await txn.CommitAsync();
            return folderExists;
        }

        public async Task<bool> UpdateFolderDescription(int folderId, string? description)
        {
            const string updateSql = @"UPDATE folders SET FolderDescription = @description WHERE FolderId = @folderId";
            const string existsSql = @"SELECT EXISTS(SELECT 1 FROM folders WHERE FolderId = @folderId)";

            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            await _connection.ExecuteAsync(updateSql, new { folderId, description }, transaction: txn);
            bool folderExists = await _connection.ExecuteScalarAsync<bool>(existsSql, new { folderId }, transaction: txn);
            await txn.CommitAsync();
            return folderExists;
        }

        public async Task<bool> MoveFolder((string Sql, DynamicParameters Parameters) folderMoveSql, List<(string Sql, DynamicParameters Parameters)> imageMoveBatchesSql)
        {
            int rowsEffectedA = 0;
            int rowsEffectedB = 0;
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            Stopwatch folderStopwatch = Stopwatch.StartNew();
            try
            {
                rowsEffectedA = await _connection.ExecuteAsync(folderMoveSql.Sql, folderMoveSql.Parameters, transaction: txn);
                folderStopwatch.Stop();
                Log.Information(
                    "Folder move folder update completed: {RowsAffected} rows in {ElapsedMilliseconds} ms",
                    rowsEffectedA,
                    folderStopwatch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                folderStopwatch.Stop();
                Log.Error(
                    ex,
                    "Folder move folder update failed after {ElapsedMilliseconds} ms",
                    folderStopwatch.ElapsedMilliseconds);
                throw;
            }
            if (imageMoveBatchesSql.Count > 0)
            {
                for (int i = 0; i < imageMoveBatchesSql.Count; i++)
                {
                    string batch = imageMoveBatchesSql[i].Sql;
                    DynamicParameters parameters = imageMoveBatchesSql[i].Parameters;
                    Stopwatch stopwatch = Stopwatch.StartNew();
                    try
                    {
                        int rowsAffected = await _connection.ExecuteAsync(batch, parameters, transaction: txn);
                        stopwatch.Stop();
                        rowsEffectedB += rowsAffected;
                        Log.Information(
                            "Folder move image batch {BatchNumber}/{BatchCount} completed: {RowsAffected} rows in {ElapsedMilliseconds} ms",
                            i + 1,
                            imageMoveBatchesSql.Count,
                            rowsAffected,
                            stopwatch.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        stopwatch.Stop();
                        Log.Error(
                            ex,
                            "Folder move image batch {BatchNumber}/{BatchCount} failed after {ElapsedMilliseconds} ms",
                            i + 1,
                            imageMoveBatchesSql.Count,
                            stopwatch.ElapsedMilliseconds);
                        throw;
                    }
                } 
            }
            await txn.CommitAsync();
            return rowsEffectedA > 0 && rowsEffectedB >= 0 ? true : false;
        }

        public async Task<bool> RenameFolder(int folderId, string oldPath, string newPath, string newFolderName, string separator)
        {
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            try
            {
                /*
                 * Updates all folder/image paths by replacing the old folder path prefix
                 * with the new folder path while preserving the remaining child path.
                 *
                 * Example:
                 * oldPath = C:\Photos\Vacation
                 * newPath = C:\Photos\Trips
                 *
                 * Existing path:
                 * C:\Photos\Vacation\Beach
                 *
                 * SUBSTRING removes the oldPath prefix, leaving:
                 * \Beach
                 *
                 * CONCAT adds the newPath prefix:
                 * C:\Photos\Trips\Beach
                 *
                 * CHAR_LENGTH(@oldPath) + 1 starts the substring immediately after the
                 * old path. MySQL SUBSTRING uses 1-based indexing.
                 *
                 * The WHERE clause updates the renamed folder and all descendant folders
                 * by matching the exact old path or paths beneath it.
                 *
                 */
                string updateFoldersSql = @"
                    UPDATE folders
                    SET 
                        FolderName = 
                            CASE 
                                WHEN FolderId = @folderId 
                                THEN @newFolderName ELSE FolderName 
                            END,

                        FolderPath = CONCAT(@newPath, SUBSTRING(FolderPath, CHAR_LENGTH(@oldPath) + 1)),

                        CoverImagePath = 
                            CASE
                                WHEN CoverImagePath IS NULL OR CoverImagePath = '' 
                                THEN CoverImagePath
                                ELSE CONCAT(@newPath, SUBSTRING(CoverImagePath, CHAR_LENGTH(@oldPath) + 1))
                            END
                    WHERE FolderPath = @oldPath OR LEFT(FolderPath, CHAR_LENGTH(@oldPath) + 1) = CONCAT(@oldPath, @separator)";

                string updateImagesSql = @"
                    UPDATE images
                    SET 
                        ImageFolderPath = CONCAT(@newPath, SUBSTRING(ImageFolderPath, CHAR_LENGTH(@oldPath) + 1)),
                        ImagePath = CONCAT(@newPath, SUBSTRING(ImagePath, CHAR_LENGTH(@oldPath) + 1))
                    WHERE ImageFolderPath = @oldPath OR LEFT(ImageFolderPath, CHAR_LENGTH(@oldPath) + 1) = CONCAT(@oldPath, @separator)";

                int folderRowsEffected = await _connection.ExecuteAsync(updateFoldersSql, new { folderId, newFolderName, oldPath, newPath, separator }, transaction: txn);
                int imageRowsEffected = await _connection.ExecuteAsync(updateImagesSql, new { oldPath, newPath, separator }, transaction: txn);

                await txn.CommitAsync();
                return folderRowsEffected > 0 && imageRowsEffected >= 0;
            }
            catch (Exception ex) 
            {
                Log.Error(ex, "Rename folder db method failed.");
                await txn.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateFolderTags(Folder folder, string newTag)
        {
            int rowsEffectedA = 0;
            int rowsEffectedB = 0;
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            //insert newTag if its already there IGNORE
            string sql1 = @"INSERT IGNORE INTO tags (TagName) VALUES (@newTag)";
            rowsEffectedA = await _connection.ExecuteAsync(sql1, new { newTag = newTag }, transaction: txn);
            //get newTag id
            string sql2 = @"SELECT TagId FROM tags WHERE TagName = @newTag";
            int newTagId = await _connection.QuerySingleOrDefaultAsync<int>(sql2, new { newTag }, transaction: txn);
            //insert into folder_tags_join if its already there IGNORE
            string sql3 = @"INSERT IGNORE INTO folder_tags_join (FolderId, TagId) VALUES (@folderId, @tagId)";
            rowsEffectedB = await _connection.ExecuteAsync(sql3, new { folderId = folder.FolderId, tagId = newTagId }, transaction: txn);

            await txn.CommitAsync();
            return rowsEffectedA + rowsEffectedB >= 1 ? true : false;
        }

        public async Task<bool> AddTagToAllFoldersInCurrentDirectory(List<string> folderInsertTagSqlBatches)
        {
            int rowsEffected = 0;
            foreach (string sql in folderInsertTagSqlBatches)
            {
                int rows = await _connection.ExecuteAsync(sql);
                rowsEffected += rows;
            }
            return rowsEffected > 0 ? true : false;
        }
        public async Task<bool> DeleteFolderTag(FolderTag tag)
        {
            int rowsEffected = 0;
            string sql = @"DELETE FROM folder_tags_join WHERE FolderId = @folderId AND TagId = @tagId";
            rowsEffected = await _connection.ExecuteAsync(sql, new { folderId = tag.FolderId, tagId = tag.TagId });
            return rowsEffected > 0 ? true : false;
        }

        public async Task<bool> DeleteLibrary()
        {
            int rowsEffected = 0;
            MySqlTransaction txn = await _connection.BeginTransactionAsync();
            string sql1 = @"DELETE FROM folders WHERE FolderId >= 1";
            string sql2 = @"ALTER TABLE folders AUTO_INCREMENT = 1";
            string sql3 = @"ALTER TABLE images AUTO_INCREMENT = 1";
            string sql4 = @"DELETE FROM tags WHERE TagId >= 1";
            string sql5 = @"ALTER TABLE tags AUTO_INCREMENT = 1";
            string sql6 = @"DELETE FROM folder_saved_favorites WHERE SavedId >=1";
            string sql7 = @"UPDATE saved_directory SET SavedDirectory = '', SavedFolderPage=1, SavedTotalFolderPages=1, SavedImagePage=1, SavedTotalImagePages=1, XVector=0, YVector=0 WHERE SavedDirectoryId=1";
            string sql8 = @"DELETE FROM image_dates";
            string sql9 = @"UPDATE settings SET ExternalImageViewerExePath = null, FileExplorerExePath = null WHERE SettingsId = 1";

            rowsEffected = await _connection.ExecuteAsync(sql1, transaction: txn);
            await _connection.ExecuteAsync(sql2, transaction: txn);
            await _connection.ExecuteAsync(sql3, transaction: txn);
            await _connection.ExecuteAsync(sql4, transaction: txn);
            await _connection.ExecuteAsync(sql5, transaction: txn);
            await _connection.ExecuteAsync(sql6, transaction: txn);
            await _connection.ExecuteAsync(sql7, transaction: txn);
            await _connection.ExecuteAsync(sql8, transaction: txn);
            await _connection.ExecuteAsync(sql9, transaction: txn);

            await txn.CommitAsync();
            return rowsEffected > 0 ? true : false;
        }

        public async Task<bool> RemoveTagOnAllFolders(Tag selectedTag)
        {
            int rowsEffectedA = 0;
            int rowsEffectedB = 0;
            MySqlTransaction txn = await _connection.BeginTransactionAsync();

            //remove from folder_tags_join
            string removeFolderTagsJoin = @"DELETE FROM folder_tags_join WHERE TagId = @tagId";
            rowsEffectedA = await _connection.ExecuteAsync(removeFolderTagsJoin, new { tagId = selectedTag.TagId }, transaction: txn);

            //check for tag in image_tags_join
            string tagInImageTagsJoin = @"SELECT COUNT(*) FROM image_tags_join WHERE TagId = @tagId";
            int numTagInImageTagsJoin = await _connection.QuerySingleAsync<int>(tagInImageTagsJoin, new { tagId = selectedTag.TagId }, transaction: txn);

            //if tag not present in image_tags_join
            //  --remove from tags table
            if (numTagInImageTagsJoin == 0)
            {
                string removeFromTagsTable = @"DELETE FROM tags WHERE TagId = @tagId";
                rowsEffectedB = await _connection.ExecuteAsync(removeFromTagsTable, new { tagId = selectedTag.TagId }, transaction: txn);
            }
            await txn.CommitAsync();
            return rowsEffectedA + rowsEffectedB >= 1 ? true : false;
        }

        public async Task SaveFolderToFavorites(int folderId)
        {
            string sql = @"INSERT IGNORE INTO folder_saved_favorites (FolderId) VALUES (@folderId)";
            await _connection.ExecuteAsync(sql, new { folderId });
        }

        public async Task DeleteAllFavoriteFolders()
        {
            string sql = @"DELETE FROM folder_saved_favorites";
            await _connection.ExecuteAsync(sql);
        }
    }
}
