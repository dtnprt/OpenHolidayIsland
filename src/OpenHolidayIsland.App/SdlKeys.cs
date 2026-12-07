using OpenHolidayIsland.Core.Platform;
using SDL;

namespace OpenHolidayIsland.App;

internal static class SdlKeys
{
    public static HostKey? Map(SDL_Keycode key) => key switch
    {
        SDL_Keycode.SDLK_LEFT => HostKey.Left,
        SDL_Keycode.SDLK_RIGHT => HostKey.Right,
        SDL_Keycode.SDLK_UP => HostKey.Up,
        SDL_Keycode.SDLK_DOWN => HostKey.Down,
        SDL_Keycode.SDLK_LSHIFT or SDL_Keycode.SDLK_RSHIFT => HostKey.Shift,
        SDL_Keycode.SDLK_SPACE => HostKey.Space,
        SDL_Keycode.SDLK_ESCAPE => HostKey.Escape,
        SDL_Keycode.SDLK_RETURN or SDL_Keycode.SDLK_KP_ENTER => HostKey.Enter,
        SDL_Keycode.SDLK_BACKSPACE => HostKey.Backspace,
        SDL_Keycode.SDLK_0 or SDL_Keycode.SDLK_KP_0 => HostKey.Digit0,
        SDL_Keycode.SDLK_1 => HostKey.Digit1,
        SDL_Keycode.SDLK_2 => HostKey.Digit2,
        SDL_Keycode.SDLK_3 => HostKey.Digit3,
        SDL_Keycode.SDLK_4 => HostKey.Digit4,
        SDL_Keycode.SDLK_PLUS or SDL_Keycode.SDLK_EQUALS or SDL_Keycode.SDLK_KP_PLUS => HostKey.Plus,
        SDL_Keycode.SDLK_MINUS or SDL_Keycode.SDLK_KP_MINUS => HostKey.Minus,
        SDL_Keycode.SDLK_F5 => HostKey.F5,
        SDL_Keycode.SDLK_F11 => HostKey.F11,
        SDL_Keycode.SDLK_F12 => HostKey.F12,
        SDL_Keycode.SDLK_A => HostKey.A,
        SDL_Keycode.SDLK_B => HostKey.B,
        SDL_Keycode.SDLK_D => HostKey.D,
        SDL_Keycode.SDLK_F => HostKey.F,
        SDL_Keycode.SDLK_G => HostKey.G,
        SDL_Keycode.SDLK_I => HostKey.I,
        SDL_Keycode.SDLK_M => HostKey.M,
        SDL_Keycode.SDLK_N => HostKey.N,
        SDL_Keycode.SDLK_Z => HostKey.Z,
        SDL_Keycode.SDLK_O => HostKey.O,
        SDL_Keycode.SDLK_R => HostKey.R,
        SDL_Keycode.SDLK_L => HostKey.L,
        SDL_Keycode.SDLK_P => HostKey.P,
        SDL_Keycode.SDLK_Q => HostKey.Q,
        SDL_Keycode.SDLK_E => HostKey.E,
        SDL_Keycode.SDLK_S => HostKey.S,
        SDL_Keycode.SDLK_W => HostKey.W,
        SDL_Keycode.SDLK_X => HostKey.X,
        _ => null,
    };
}
