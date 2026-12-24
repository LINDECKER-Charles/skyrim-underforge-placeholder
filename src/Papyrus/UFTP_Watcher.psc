ScriptName UFTP_Watcher Extends ObjectReference
{Marker in the Underforge: the player comes in.}

UFTP_Keeper Property Keeper Auto

Event OnCellAttach()
	Keeper.Watch()
EndEvent
