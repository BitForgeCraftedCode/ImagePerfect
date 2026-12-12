using ImagePerfect.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ImagePerfect.Repository.IRepository
{
    public interface IFolderRepository : IRepository<Folder>
    {
        //any Folder model specific database methods here
        Task<bool> AddFolderCsv(string filePath);
        Task<Folder?> GetRootFolder();
        Task<(List<Folder> folders, List<FolderTag> tags)> GetFoldersInDirectory(string directoryPath, bool ascending);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetFoldersInDirectoryByStartingLetter(string directoryPath, bool ascending, string letter);
        Task<Folder> GetFolderAtDirectory(string directoryPath);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersAtRating(int rating, bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithRatingAndTagExcludingTag(int rating, List<string>? tagNames, List<string>? tagNamesExclude, bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithNoImportedImages(bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithMetadataNotScanned(bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithoutCovers(bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithTags(List<string> tagNames, bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithDescriptionText(string text, bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithDescriptionTextAndTags(string text, List<string> tagNames, bool filterInCurrentDirectory, string currentDirectory);
        Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFavoriteFolders();
        Task<List<Folder>> GetDirectoryTree(string directoryPath);
        Task<bool> AddCoverImage(string coverImagePath, int folderId);
        Task<bool> UpdateFolderRating(int folderId, int rating);
        Task<bool> UpdateFolderDescription(int folderId, string? description);
        Task<bool> MoveFolder((string Sql, Dapper.DynamicParameters Parameters) folderMoveSql, List<(string Sql, Dapper.DynamicParameters Parameters)> imageMoveBatchesSql);
        Task<bool> RenameFolder(int folderId, string oldPath, string newPath, string newFolderName, string separator);
        Task<bool> UpdateFolderTags(Folder folder, string newTag);
        Task<bool> AddTagToAllFoldersInCurrentDirectory(List<string> folderInsertTagSqlBatches);
        Task<bool> DeleteFolderTag(FolderTag tag);
        Task<bool> DeleteLibrary();
        Task SaveFolderToFavorites(int  folderId);
        Task<bool> RemoveTagOnAllFolders(Tag selectedTag);
        Task DeleteAllFavoriteFolders();
    }
}
