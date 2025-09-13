using System;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace LandClaimList
{
    internal class LandClaimListMod : ModSystem
    {
        private ICoreServerAPI sapi;

        public override bool ShouldLoad(EnumAppSide forSide)
        {
            return forSide == EnumAppSide.Server;
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            base.StartServerSide(api);
            sapi = api;

            // Register the getlandclaim command
            api.ChatCommands.Create("getlandclaim")
                .WithDescription("Get all land claims of a specified player")
                .WithArgs(api.ChatCommands.Parsers.Word("player_name"))
                .RequiresPrivilege(Privilege.commandplayer)
                .HandleWith(OnGetLandClaim);
        }

        private TextCommandResult OnGetLandClaim(TextCommandCallingArgs args)
        {
            string targetPlayerName = (string)args.Parsers[0].GetValue();
            
            if (string.IsNullOrEmpty(targetPlayerName))
            {
                return TextCommandResult.Error("Player name cannot be empty. Usage: /getlandclaim <player_name>");
            }

            try
            {
                // Get all land claims from the server
                var allClaims = sapi.World.Claims.All;
                
                if (allClaims == null || allClaims.Count == 0)
                {
                    return TextCommandResult.Success("No land claims found on the server.");
                }

                // Find the target player UID using multiple approaches
                string targetPlayerUID = FindPlayerUID(targetPlayerName);

                // Filter claims by the target player (primarily by UID, fallback to name)
                var playerClaims = allClaims.Where(claim => 
                    (!string.IsNullOrEmpty(claim.OwnedByPlayerUid) && 
                     !string.IsNullOrEmpty(targetPlayerUID) && 
                     claim.OwnedByPlayerUid.Equals(targetPlayerUID, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(claim.LastKnownOwnerName) && 
                     claim.LastKnownOwnerName.IndexOf(targetPlayerName, StringComparison.OrdinalIgnoreCase) >= 0)
                ).ToList();

                if (playerClaims.Count == 0)
                {
                    return TextCommandResult.Success($"Player '{targetPlayerName}' has no land claims.");
                }


                string response = $"Player '{targetPlayerName}' has {playerClaims.Count} land claim{(playerClaims.Count > 1 ? "s" : "")}:\n";
                int totalArea = 0;

                for (int i = 0; i < playerClaims.Count; i++)
                {
                    var claim = playerClaims[i];
                    var center = claim.Center;
                    int claimSize = claim.SizeXZ;
                    totalArea += claimSize;

                    string claimInfo = $"{i + 1}. ";
                    
                    // Add description if available
                    if (!string.IsNullOrEmpty(claim.Description))
                    {
                        claimInfo += $"\"{claim.Description}\" ";
                    }
                    else
                    {
                        claimInfo += "Claim ";
                    }

                    claimInfo += $"at ({center.X}, {center.Y}, {center.Z}) - Size: {claimSize} blocks";
                    
                    // Add protection level info
                    if (claim.ProtectionLevel > 0)
                    {
                        claimInfo += $" (Protection Level: {claim.ProtectionLevel})";
                    }

                    response += claimInfo + "\n";
                }

                response += $"Total claimed area: {totalArea} blocks";

                return TextCommandResult.Success(response);
            }
            catch (Exception ex)
            {
                sapi.World.Logger.Error($"Error in GetLandClaim command: {ex}");
                return TextCommandResult.Error("An error occurred while retrieving land claims. Check server logs for details.");
            }
        }

        private string FindPlayerUID(string playerName)
        {
            // Try to find online player first (fastest)
            var onlinePlayer = sapi.World.AllOnlinePlayers
                .FirstOrDefault(p => p.PlayerName.Equals(playerName, StringComparison.OrdinalIgnoreCase));
            
            if (onlinePlayer != null)
            {
                return onlinePlayer.PlayerUID;
            }

            //  Try PlayerDataManager for offline players
            try
            {
                var playerData = sapi.PlayerData.GetPlayerDataByLastKnownName(playerName);
                if (playerData != null)
                {
                    return playerData.PlayerUID;
                }
            }
            catch (Exception ex)
            {
                sapi.World.Logger.Warning($"Failed to get player data by name '{playerName}': {ex.Message}");
            }

            //  Try searching all players
            var offlinePlayer = sapi.World.AllPlayers
                .FirstOrDefault(p => p.PlayerName.Equals(playerName, StringComparison.OrdinalIgnoreCase));

            if (offlinePlayer != null)
            {
                return offlinePlayer.PlayerUID;
            }

            // Try partial name matching in PlayerDataManager
            try
            {
                var allPlayerData = sapi.PlayerData.PlayerDataByUid;
                var matchingPlayer = allPlayerData.Values
                    .FirstOrDefault(pd => pd.LastKnownPlayername != null && 
                                         pd.LastKnownPlayername.IndexOf(playerName, StringComparison.OrdinalIgnoreCase) >= 0);
                
                if (matchingPlayer != null)
                {
                    return matchingPlayer.PlayerUID;
                }
            }
            catch (Exception ex)
            {
                sapi.World.Logger.Warning($"Failed to search player data for partial match '{playerName}': {ex.Message}");
            }

            return null; // Player not found
        }
    }
}
