ScriptName UFTP_Player Extends ReferenceAlias
{A save is loaded: another mod may have moved the stands, or the player may be in front of them.}

Event OnPlayerLoadGame()
	UFTP_Keeper Keeper = GetOwningQuest() as UFTP_Keeper
	Keeper.Settle()
	; A quest that starts with the game does not always do so in a save made before it existed.
	If !Keeper.Menu.IsRunning()
		Keeper.Menu.Start()
	EndIf
EndEvent
