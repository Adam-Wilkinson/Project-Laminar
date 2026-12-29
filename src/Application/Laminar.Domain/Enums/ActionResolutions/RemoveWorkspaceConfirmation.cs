namespace Laminar.Domain.Enums.ActionResolutions;

public enum RemoveWorkspaceConfirmation
{
    /// <summary>
    /// The folder should be taken out of the list of root folders, but not deleted from disk
    /// </summary>
    Forget,
    
    /// <summary>
    /// The folder should be forgotten, and any information stored about it should be deleted
    /// </summary>
    ForgetAndCleanup,
    
    /// <summary>
    /// The folder should be deleted from disk
    /// </summary>
    Delete,
}