ScriptName UFTP_Room Hidden
{Brings an object of ours to the place of one of the base game.}

; akPlace may be disabled: only its numbers are read. The move itself aims at akAnchor, which never is. What is already in place stays.
Function Bring(ObjectReference akWhat, ObjectReference akPlace, ObjectReference akAnchor) Global
	Float X = akPlace.GetPositionX()
	Float Y = akPlace.GetPositionY()
	Float Z = akPlace.GetPositionZ()
	Float AngleX = akPlace.GetAngleX()
	Float AngleY = akPlace.GetAngleY()
	Float AngleZ = akPlace.GetAngleZ()

	; A cell out of memory may be told as None: that is not "the same one".
	Cell Here = akWhat.GetParentCell()
	Bool Same = Here && Here == akAnchor.GetParentCell()
	Same = Same && Near(akWhat.GetPositionX(), X) && Near(akWhat.GetPositionY(), Y) && Near(akWhat.GetPositionZ(), Z)
	Same = Same && Near(akWhat.GetAngleX(), AngleX) && Near(akWhat.GetAngleY(), AngleY) && Near(akWhat.GetAngleZ(), AngleZ)
	If !Same
		akWhat.MoveTo(akAnchor, X - akAnchor.GetPositionX(), Y - akAnchor.GetPositionY(), Z - akAnchor.GetPositionZ(), False)
		akWhat.SetAngle(AngleX, AngleY, AngleZ)
	EndIf
EndFunction

Bool Function Near(Float afOne, Float afOther) Global
	Return Math.abs(afOne - afOther) < 0.1
EndFunction
