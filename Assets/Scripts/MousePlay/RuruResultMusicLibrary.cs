using UnityEngine;

// A Resources-held reference asset keeps the original audio assets included
// in player builds, without moving or duplicating the user's source files.
public sealed class RuruResultMusicLibrary : ScriptableObject
{
    public const string ResourceName="RuruResultMusicLibrary";
    public const string SuccessName="곡_성공";
    public const string FailureName="곡_실패";
    public AudioClip success;
    public AudioClip failure;

    public AudioClip Select(bool failed)=>failed?failure:success;
    public static string ClipName(bool failed)=>failed?FailureName:SuccessName;
}
