using System;
using System.Collections.Generic;
using System.IO;
using Steamworks;
using UnityEditor;
using UnityEngine;

namespace ColorlessOdyssey
{
    /// <summary>
    /// Uploads a mod on the Steam Workshop of the game from the editor (<see cref="ModWorkshop.Publisher"/>): creates the item
    /// the first time, then uploads the content, preview, title, description, visibility, tags and change note.
    /// Steam is started for the game app (<see cref="ModPaths.WorkshopAppId"/>) and stopped at the end.
    /// Only compiled when Steamworks.NET is in the project.
    /// </summary>
    public sealed class ModWorkshopPublisher
    {
        private const string ProgressTitle = "Steam Workshop";

        private static ModWorkshopPublisher _current;

        private readonly ModWorkshopRequest _request;

        private CallResult<CreateItemResult_t> _createResult;
        private CallResult<SubmitItemUpdateResult_t> _submitResult;
        private UGCUpdateHandle_t _updateHandle;
        private bool _isUploading;
        private bool _needsLegalAgreement;
        // Set by the callbacks: Steam cannot be shut down while it dispatches them, the publication ends after the dispatch
        private bool _isFinishRequested;

        private ModWorkshopPublisher(ModWorkshopRequest request)
        {
            _request = request;
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            ModWorkshop.Publisher = Publish;
        }

        private static void Publish(ModWorkshopRequest request)
        {
            if (_current != null)
            {
                Debug.LogError("[ModWorkshop] A publication is already running.");

                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[ModWorkshop] Stop the play mode before publishing a mod.");

                return;
            }

            if (!InitializeSteam())
            {
                return;
            }

            _current = new ModWorkshopPublisher(request);
            _current.Run();
        }

        private static bool InitializeSteam()
        {
            // Read by Steam like a steam_appid.txt: the item belongs to the game, whatever the project
            Environment.SetEnvironmentVariable("SteamAppId", ModPaths.WorkshopAppId.ToString());
            Environment.SetEnvironmentVariable("SteamGameId", ModPaths.WorkshopAppId.ToString());

            try
            {
                if (!SteamAPI.Init())
                {
                    Debug.LogError("[ModWorkshop] Steam cannot be initialized: start Steam with an account owning the game.");

                    return false;
                }
            }
            catch (DllNotFoundException exception)
            {
                Debug.LogError($"[ModWorkshop] The Steam library is missing: {exception.Message}");

                return false;
            }

            var appId = SteamUtils.GetAppID().m_AppId;

            if (appId == ModPaths.WorkshopAppId)
            {
                return true;
            }

            Debug.LogError($"[ModWorkshop] Steam is running for the app {appId} instead of {ModPaths.WorkshopAppId}: restart the " +
                           "editor (Steam keeps the app of the first initialization) and check the steam_appid.txt of the project.");
            SteamAPI.Shutdown();

            return false;
        }

        private void Run()
        {
            EditorApplication.update += Update;
            AssemblyReloadEvents.beforeAssemblyReload += Finish;

            if (_request.WorkshopId != 0)
            {
                SubmitUpdate();

                return;
            }

            EditorUtility.DisplayProgressBar(ProgressTitle, "Creating the Workshop item...", 0f);

            _createResult = CallResult<CreateItemResult_t>.Create(OnItemCreated);
            _createResult.Set(SteamUGC.CreateItem(new AppId_t(ModPaths.WorkshopAppId), EWorkshopFileType.k_EWorkshopFileTypeCommunity));
        }

        private void OnItemCreated(CreateItemResult_t result, bool ioFailure)
        {
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Fail($"The creation of the Workshop item failed ({(ioFailure ? "IO failure" : result.m_eResult.ToString())}).");

                return;
            }

            _needsLegalAgreement = result.m_bUserNeedsToAcceptWorkshopLegalAgreement;
            _request.WorkshopId = result.m_nPublishedFileId.m_PublishedFileId;

            // The uploaded manifest knows its Workshop item
            var manifest = ModManifest.Read(_request.ContentFolder);

            if (manifest != null)
            {
                manifest.WorkshopId = _request.WorkshopId;
                manifest.Write(_request.ContentFolder);
            }

            // Saved right away by the ModData: the item exists even if the upload fails, the next publication updates it
            _request.OnItemCreated?.Invoke(_request.WorkshopId);
            Debug.Log($"[ModWorkshop] Workshop item {_request.WorkshopId} created for {_request.Title}.");
            SubmitUpdate();
        }

        private void SubmitUpdate()
        {
            _updateHandle = SteamUGC.StartItemUpdate(new AppId_t(ModPaths.WorkshopAppId), new PublishedFileId_t(_request.WorkshopId));

            SteamUGC.SetItemTitle(_updateHandle, _request.Title);
            SteamUGC.SetItemDescription(_updateHandle, _request.Description ?? string.Empty);
            SteamUGC.SetItemVisibility(_updateHandle, (ERemoteStoragePublishedFileVisibility) _request.Visibility);
            SteamUGC.SetItemTags(_updateHandle, GetTags());

            if (!SteamUGC.SetItemContent(_updateHandle, _request.ContentFolder))
            {
                Fail($"The content folder {_request.ContentFolder} is refused by Steam.");

                return;
            }

            if (!string.IsNullOrEmpty(_request.PreviewPath) && !SteamUGC.SetItemPreview(_updateHandle, _request.PreviewPath))
            {
                Debug.LogWarning($"[ModWorkshop] The preview {_request.PreviewPath} is refused by Steam (1 MB at most).");
            }

            _submitResult = CallResult<SubmitItemUpdateResult_t>.Create(OnItemSubmitted);
            _submitResult.Set(SteamUGC.SubmitItemUpdate(_updateHandle, _request.ChangeNote ?? string.Empty));
            _isUploading = true;
        }

        private List<string> GetTags()
        {
            var tags = new List<string>();

            foreach (var tag in _request.Tags)
            {
                if (!string.IsNullOrWhiteSpace(tag) && !tags.Contains(tag.Trim()))
                {
                    tags.Add(tag.Trim());
                }
            }

            return tags;
        }

        private void OnItemSubmitted(SubmitItemUpdateResult_t result, bool ioFailure)
        {
            _isUploading = false;

            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Fail($"The upload of {_request.Title} failed ({(ioFailure ? "IO failure" : result.m_eResult.ToString())})." +
                     (result.m_eResult == EResult.k_EResultInvalidParam ? InvalidParamHint : string.Empty));

                return;
            }

            var url = $"https://steamcommunity.com/sharedfiles/filedetails/?id={_request.WorkshopId}";

            Debug.Log($"[ModWorkshop] {_request.Title} published: {url}");

            // The item stays hidden until the legal agreement of the Workshop is accepted on its page
            if (_needsLegalAgreement || result.m_bUserNeedsToAcceptWorkshopLegalAgreement)
            {
                Debug.LogWarning("[ModWorkshop] Accept the Steam Workshop legal agreement on the item page to make it visible.");
            }

            Application.OpenURL(url);
            _isFinishRequested = true;
        }

        private const string InvalidParamHint = " Check in the Steamworks settings of the app that the Workshop allows the " +
                                                "file transfer with ISteamUGC and that the Steam Cloud has a byte quota, then " +
                                                "publish the changes of the app.";

        private void Update()
        {
            SteamAPI.RunCallbacks();

            if (_isFinishRequested)
            {
                Finish();

                return;
            }

            if (!_isUploading)
            {
                return;
            }

            var status = SteamUGC.GetItemUpdateProgress(_updateHandle, out var processed, out var total);
            var progress = total > 0 ? (float) processed / total : 0f;

            EditorUtility.DisplayProgressBar(ProgressTitle, $"{GetStatusText(status)} ({processed / 1024} / {total / 1024} KB)", progress);
        }

        private static string GetStatusText(EItemUpdateStatus status)
        {
            return status switch
            {
                EItemUpdateStatus.k_EItemUpdateStatusPreparingConfig => "Preparing the configuration",
                EItemUpdateStatus.k_EItemUpdateStatusPreparingContent => "Preparing the content",
                EItemUpdateStatus.k_EItemUpdateStatusUploadingContent => "Uploading the content",
                EItemUpdateStatus.k_EItemUpdateStatusUploadingPreviewFile => "Uploading the preview",
                EItemUpdateStatus.k_EItemUpdateStatusCommittingChanges => "Committing the changes",
                _ => "Waiting for Steam"
            };
        }

        /// <summary>Called from the callbacks of Steam: the publication ends after their dispatch, in <see cref="Update"/>.</summary>
        private void Fail(string message)
        {
            Debug.LogError($"[ModWorkshop] {message}");
            _isUploading = false;
            _isFinishRequested = true;
        }

        /// <summary>Stops Steam: never from a callback of Steam, it would crash the editor when the dispatch resumes.</summary>
        private void Finish()
        {
            if (_current != this)
            {
                return;
            }

            EditorApplication.update -= Update;
            AssemblyReloadEvents.beforeAssemblyReload -= Finish;
            EditorUtility.ClearProgressBar();
            _createResult?.Dispose();
            _submitResult?.Dispose();
            SteamAPI.Shutdown();
            _current = null;
        }
    }
}
