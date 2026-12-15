using System;
using System.Linq;
using System.Reflection;
using Y700Switch2V60Viiper;

internal static class KeyboardMappingRegressionTests
{
    public static void Run(Action<bool,string> check)
    {
        Type parser=typeof(FaceButtonProfile).Assembly.GetType("Y700Switch2V60Viiper.KeyboardShortcutParser",throwOnError:true)!;
        var tryParse=parser.GetMethod("TryParse",BindingFlags.Public|BindingFlags.Static)!;
        object?[] args=["Win+Alt+PrintScreen",null];
        bool parsed=(bool)tryParse.Invoke(null,args)!;
        ushort[] chord=(ushort[])args[1]!;
        check(parsed&&chord.SequenceEqual(new ushort[]{0x12,0x5B,0x2C}),
            "Win+Alt+PrintScreen parses into the expected virtual keys");

        var orderDown=parser.GetMethod("OrderForKeyDown",BindingFlags.Public|BindingFlags.Static)!;
        var orderUp=parser.GetMethod("OrderForKeyUp",BindingFlags.Public|BindingFlags.Static)!;
        ushort[] down=(ushort[])orderDown.Invoke(null,new object[]{chord})!;
        ushort[] up=(ushort[])orderUp.Invoke(null,new object[]{chord})!;
        check(down.SequenceEqual(new ushort[]{0x12,0x5B,0x2C}),
            "keyboard chord presses all modifiers before the main key");
        check(up.SequenceEqual(new ushort[]{0x2C,0x5B,0x12}),
            "keyboard chord releases the main key before releasing modifiers");

        var extended=parser.GetMethod("IsExtendedKey",BindingFlags.Public|BindingFlags.Static)!;
        check((bool)extended.Invoke(null,new object[]{(ushort)0x5B})! &&
              (bool)extended.Invoke(null,new object[]{(ushort)0xA5})!,
            "Windows and right-Alt keys use KEYEVENTF_EXTENDEDKEY");
    }
}
