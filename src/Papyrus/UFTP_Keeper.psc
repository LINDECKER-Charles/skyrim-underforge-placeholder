ScriptName UFTP_Keeper Extends Quest
{Brings our objects to the stands of the Underforge, keeps them in step with the totems while the player is there, and knows what to tell.}

UFTP_Stand[] Property Stands Auto
{In the order in which Aela looks for their totems.}
ObjectReference Property Watcher Auto
{Our marker in the Underforge: tells when the player comes in.}
ObjectReference Property Anchor Auto
{Marker of the base game in the Underforge, always enabled.}
Quest Property Menu Auto
{Page of the mod in the menu of SkyUI. It does nothing without SkyUI.}
GlobalVariable Property ShowHints Auto
{0: an empty stand only tells that it is empty.}
Message Property HintsOff Auto
Quest Property Hunt Auto
{Totems of Hircine: starts again for each totem.}
Quest Property LastStoryQuest Auto
{Glory of the Dead: no totem before its end.}
CompanionsHousekeepingScript Property Companions Auto

; Seconds between two looks: Aela may give her word in the Underforge itself.
Float Property Interval = 0.5 AutoReadOnly

Event OnInit()
	Settle()
EndEvent

; Everything starts in a room of our own that no player sees, so that the plugin does not edit the Underforge. Run again after each load: another mod may have moved
; the stands since.
Function Settle()
	UFTP_Room.Bring(Watcher, Anchor, Anchor)
	Int Index = Stands.Length
	While Index > 0
		Index -= 1
		Stands[Index].Settle(Anchor)
	EndWhile
	Watch()
EndFunction

Function Watch()
	RegisterForSingleUpdate(0.1)
EndFunction

; Goes on only while the player is in the Underforge and a totem is missing.
Event OnUpdate()
	Bool Missing = False
	Int Index = Stands.Length
	While Index > 0
		Index -= 1
		Missing = Stands[Index].Refresh() || Missing
	EndWhile
	Cell Underforge = Watcher.GetParentCell()
	If Missing && Underforge && Underforge.IsAttached()
		RegisterForSingleUpdate(Interval)
	EndIf
EndEvent

Int Function CountTotems()
	Int Count = 0
	Int Index = Stands.Length
	While Index > 0
		Index -= 1
		If Stands[Index].IsFilled()
			Count += 1
		EndIf
	EndWhile
	Return Count
EndFunction

Function Tell(UFTP_Stand akStand)
	Int Count = CountTotems()
	If ShowHints.GetValue() == 0.0
		HintsOff.Show()
	ElseIf IsHuntOn() && Stands.Find(akStand) == Count
		akStand.HuntHint.Show(Count)
	ElseIf !LastStoryQuest.IsCompleted()
		akStand.EarlyHint.Show()
	ElseIf !Companions.PlayerHasBeastBlood
		akStand.CuredHint.Show(Count)
	Else
		akStand.Hint.Show(Count)
	EndIf
EndFunction

; From the moment the player accepts the hunt until Aela has seen the totem: the receptacle takes over then.
Bool Function IsHuntOn()
	Int Stage = Hunt.GetStage()
	Return Hunt.IsRunning() && Stage >= 10 && Stage < 20
EndFunction
