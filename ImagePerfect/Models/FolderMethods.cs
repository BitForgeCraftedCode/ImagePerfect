using ImagePerfect.Repository.IRepository;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;


namespace ImagePerfect.Models
{
    public class FolderMethods
    {
        private readonly IUnitOfWork _unitOfWork;
        
        public FolderMethods(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<Folder> GetFolderById(int? id)
        {
            return await _unitOfWork.Folder.GetById(id);
        }
        public async Task<List<Folder>> GetAllFolders()
        {
            return (await _unitOfWork.Folder.GetAll()).ToList();
        }

        public async Task<Folder?> GetRootFolder()
        {
            return await _unitOfWork.Folder.GetRootFolder();
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetFoldersInDirectory(string directoryPath, bool ascending)
        {
            return await _unitOfWork.Folder.GetFoldersInDirectory(directoryPath, ascending);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetFoldersInDirectoryByStartingLetter(string directoryPath, bool ascending, string letter)
        {
            return await _unitOfWork.Folder.GetFoldersInDirectoryByStartingLetter(directoryPath, ascending, letter);
        }

        public async Task<Folder> GetFolderAtDirectory(string directoryPath)
        {
            return await _unitOfWork.Folder.GetFolderAtDirectory(directoryPath);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersAtRating(int rating, bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersAtRating(rating, filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithRatingAndTagExcludingTag(int rating, List<string>? tagNames, List<string>? tagNamesExclude, bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithRatingAndTagExcludingTag(rating, tagNames, tagNamesExclude, filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithNoImportedImages(bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithNoImportedImages(filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithMetadataNotScanned(bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithMetadataNotScanned(filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithoutCovers(bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithoutCovers(filterInCurrentDirectory, currentDirectory);
        }
        
        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithTags(List<string> tagNames, bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithTags(tagNames, filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithDescriptionText(string text, bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithDescriptionText(text, filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFoldersWithDescriptionTextAndTags(string text, List<string> tagNames, bool filterInCurrentDirectory, string currentDirectory)
        {
            return await _unitOfWork.Folder.GetAllFoldersWithDescriptionTextAndTags(text, tagNames, filterInCurrentDirectory, currentDirectory);
        }

        public async Task<(List<Folder> folders, List<FolderTag> tags)> GetAllFavoriteFolders()
        {
            return await _unitOfWork.Folder.GetAllFavoriteFolders();
        }

        public async Task<List<Folder>> GetDirectoryTree(string directoryPath)
        {
            return await _unitOfWork.Folder.GetDirectoryTree(directoryPath);
        }

        public async Task<bool> DeleteAllFolders()
        {
            return await _unitOfWork.Folder.DeleteLibrary();
        }

        public async Task<bool> UpdateFolder(Folder folder)
        {
            return await _unitOfWork.Folder.Update(folder);
        }

        public async Task<bool> UpdateFolderRating(int folderId, int rating)
        {
            return await _unitOfWork.Folder.UpdateFolderRating(folderId, rating);
        }

        public async Task<bool> UpdateFolderDescription(int folderId, string? description)
        {
            return await _unitOfWork.Folder.UpdateFolderDescription(folderId, description);
        }

        public async Task<bool> UpdateCoverImage(string coverImagePath, int folderId)
        {
            return await _unitOfWork.Folder.AddCoverImage(coverImagePath, folderId);
        }

        public async Task<bool> MoveFolder((string Sql, Dapper.DynamicParameters Parameters) folderMoveSql, List<(string Sql, Dapper.DynamicParameters Parameters)> imageMoveBatchesSql)
        {
            return await _unitOfWork.Folder.MoveFolder(folderMoveSql, imageMoveBatchesSql);
        }

        public async Task<bool> RenameFolder(int folderId, string oldPath, string newPath, string newFolderName, string separator)
        {
            return await _unitOfWork.Folder.RenameFolder(folderId, oldPath, newPath, newFolderName, separator);
        }

        public async Task<bool> DeleteFolder(int id)
        {
            return await _unitOfWork.Folder.Delete(id);
        }

        public async Task<bool> CreateNewFolder(Folder newFolder)
        {
            return await _unitOfWork.Folder.Add(newFolder);
        }

        public async Task<bool> UpdateFolderTags(Folder folder, string newTag)
        {
            return await _unitOfWork.Folder.UpdateFolderTags(folder, newTag);
        }

        public async Task<bool> AddTagToAllFoldersInCurrentDirectory(List<string> folderInsertTagSqlBatches)
        {
            return await _unitOfWork.Folder.AddTagToAllFoldersInCurrentDirectory(folderInsertTagSqlBatches);
        }

        public async Task<bool> DeleteFolderTag(FolderTag tag)
        {
            return await _unitOfWork.Folder.DeleteFolderTag(tag);
        }

        public async Task SaveFolderToFavorites(int folderId)
        {
            await _unitOfWork.Folder.SaveFolderToFavorites(folderId);
        }

        public async Task RemoveAllFavoriteFolders()
        {
            await _unitOfWork.Folder.DeleteAllFavoriteFolders();
        }

        public async Task<bool> RemoveTagOnAllFolders(Tag selectedTag)
        {
            return await _unitOfWork.Folder.RemoveTagOnAllFolders(selectedTag);
        }
    }
}
