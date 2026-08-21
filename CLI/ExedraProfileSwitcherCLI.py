#!/usr/bin/env python3
"""
Exedra Profile Switcher CLI
Unofficial fan-made utility for switching local Magia Exedra Global/Japan profiles.

Standard library only. Windows only.
"""

from __future__ import annotations

import ctypes
import os
import shutil
import subprocess
import sys
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path
from typing import Optional


APP_NAME = "Exedra Profile Switcher CLI"
APP_VERSION = "0.1.0-alpha"

PROCESS_NAME = "MadokaExedra.exe"
STEAM_URI = "steam://rungameid/2987800"
MUTEX_NAME = r"Local\ExedraProfileSwitcher.SingleInstance"

REGION_UNKNOWN = "Unknown"
REGION_GLOBAL = "Global"
REGION_JAPAN = "Japan"
REGION_PENDING_GLOBAL = "PendingGlobal"
REGION_PENDING_JAPAN = "PendingJapan"

VALID_STATES = {
    REGION_UNKNOWN,
    REGION_GLOBAL,
    REGION_JAPAN,
    REGION_PENDING_GLOBAL,
    REGION_PENDING_JAPAN,
}


def _require_windows() -> None:
    if os.name != "nt":
        print("This utility currently supports Windows only.")
        raise SystemExit(1)


def _safe_env_path(name: str, fallback: Path) -> Path:
    value = os.environ.get(name)
    return Path(value) if value else fallback


USER_PROFILE = _safe_env_path("USERPROFILE", Path.home())
LOCAL_APPDATA = _safe_env_path(
    "LOCALAPPDATA",
    USER_PROFILE / "AppData" / "Local",
)

ROOT_PATH = USER_PROFILE / "AppData" / "LocalLow" / "Aniplex"
CONFIG_DIR = LOCAL_APPDATA / "ExedraProfileSwitcher"
STATE_PATH = CONFIG_DIR / "active_profile.txt"
REMINDER_PATH = CONFIG_DIR / "show_account_link_warning.txt"
LOG_DIR = CONFIG_DIR / "Logs"


@dataclass(frozen=True)
class Result:
    success: bool
    created_new_profile: bool
    message: str


class SingleInstance:
    """Uses the same named mutex as the GUI, so GUI and CLI cannot mutate profiles simultaneously."""

    ERROR_ALREADY_EXISTS = 183

    def __init__(self, name: str) -> None:
        self.name = name
        self.handle: Optional[int] = None
        self._kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
        self._kernel32.CreateMutexW.argtypes = [
            ctypes.c_void_p,
            ctypes.c_bool,
            ctypes.c_wchar_p,
        ]
        self._kernel32.CreateMutexW.restype = ctypes.c_void_p
        self._kernel32.ReleaseMutex.argtypes = [ctypes.c_void_p]
        self._kernel32.ReleaseMutex.restype = ctypes.c_bool
        self._kernel32.CloseHandle.argtypes = [ctypes.c_void_p]
        self._kernel32.CloseHandle.restype = ctypes.c_bool

    def acquire(self) -> bool:
        ctypes.set_last_error(0)
        handle = self._kernel32.CreateMutexW(None, True, self.name)
        if not handle:
            raise ctypes.WinError(ctypes.get_last_error())

        self.handle = int(handle)
        if ctypes.get_last_error() == self.ERROR_ALREADY_EXISTS:
            self._kernel32.CloseHandle(ctypes.c_void_p(self.handle))
            self.handle = None
            return False

        return True

    def close(self) -> None:
        if self.handle:
            self._kernel32.ReleaseMutex(ctypes.c_void_p(self.handle))
            self._kernel32.CloseHandle(ctypes.c_void_p(self.handle))
            self.handle = None

    def __enter__(self) -> "SingleInstance":
        if not self.acquire():
            print("Exedra Profile Switcher is already running.")
            raise SystemExit(1)
        return self

    def __exit__(self, exc_type, exc, tb) -> None:
        self.close()


def log(message: str) -> None:
    try:
        LOG_DIR.mkdir(parents=True, exist_ok=True)
        path = LOG_DIR / f"{datetime.now():%Y-%m-%d}.log"
        with path.open("a", encoding="utf-8") as file:
            file.write(f"[{datetime.now():%H:%M:%S}] [CLI/Python] {message}\n")
    except OSError:
        # Logging must never break profile operations.
        pass


def is_game_running() -> bool:
    creationflags = getattr(subprocess, "CREATE_NO_WINDOW", 0)
    try:
        result = subprocess.run(
            [
                "tasklist",
                "/FI",
                f"IMAGENAME eq {PROCESS_NAME}",
                "/FO",
                "CSV",
                "/NH",
            ],
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="ignore",
            creationflags=creationflags,
            check=False,
        )
        return PROCESS_NAME.lower() in result.stdout.lower()
    except OSError:
        # Fail safe: if process detection itself breaks, do not assume the game is running.
        return False


def launch_game() -> Result:
    if is_game_running():
        return Result(False, False, "Magia Exedra is already running.")

    try:
        os.startfile(STEAM_URI)  # type: ignore[attr-defined]
        log("Steam launch requested.")
        return Result(True, False, "Launch request sent to Steam.")
    except OSError as exc:
        log(f"Steam launch failed: {type(exc).__name__}: {exc}")
        return Result(False, False, f"Could not open Steam: {exc}")


def open_path(path: Path) -> Result:
    try:
        path.mkdir(parents=True, exist_ok=True)
        os.startfile(str(path))  # type: ignore[attr-defined]
        return Result(True, False, f"Opened: {path}")
    except OSError as exc:
        log(f"Could not open path {path}: {type(exc).__name__}: {exc}")
        return Result(False, False, f"Could not open folder: {exc}")


class ProfileManager:
    def __init__(self, root_path: Path = ROOT_PATH, config_dir: Path = CONFIG_DIR) -> None:
        self.root_path = root_path
        self.config_dir = config_dir

        self.active_path = self.root_path / "MadokaExedra"
        self.global_path = self.root_path / "MadokaExedra_GLOBAL"
        self.japan_path = self.root_path / "MadokaExedra_JP"

        self.state_path = self.config_dir / "active_profile.txt"
        self.reminder_path = self.config_dir / "show_account_link_warning.txt"

    @property
    def active_exists(self) -> bool:
        return self.active_path.is_dir()

    @property
    def global_exists(self) -> bool:
        return self.global_path.is_dir()

    @property
    def japan_exists(self) -> bool:
        return self.japan_path.is_dir()

    def get_saved_region(self) -> str:
        try:
            if not self.state_path.exists():
                return REGION_UNKNOWN
            value = self.state_path.read_text(encoding="utf-8").strip()
            return value if value in VALID_STATES else REGION_UNKNOWN
        except OSError:
            return REGION_UNKNOWN

    def save_region(self, region: str) -> None:
        if region not in VALID_STATES:
            raise ValueError(f"Invalid profile state: {region}")
        self.config_dir.mkdir(parents=True, exist_ok=True)
        self.state_path.write_text(region, encoding="utf-8")

    def get_show_account_link_warning(self) -> bool:
        try:
            if not self.reminder_path.exists():
                return True
            value = self.reminder_path.read_text(encoding="utf-8").strip().lower()
            if value == "true":
                return True
            if value == "false":
                return False
        except OSError:
            pass
        return True

    def set_show_account_link_warning(self, enabled: bool) -> None:
        self.config_dir.mkdir(parents=True, exist_ok=True)
        self.reminder_path.write_text("True" if enabled else "False", encoding="utf-8")

    @staticmethod
    def is_pending(region: str) -> bool:
        return region in {REGION_PENDING_GLOBAL, REGION_PENDING_JAPAN}

    @staticmethod
    def pending_for(region: str) -> str:
        if region == REGION_GLOBAL:
            return REGION_PENDING_GLOBAL
        if region == REGION_JAPAN:
            return REGION_PENDING_JAPAN
        raise ValueError("Only Global or Japan can become pending.")

    @staticmethod
    def confirmed_from_pending(region: str) -> str:
        if region == REGION_PENDING_GLOBAL:
            return REGION_GLOBAL
        if region == REGION_PENDING_JAPAN:
            return REGION_JAPAN
        raise ValueError("Region is not pending.")

    @staticmethod
    def opposite(region: str) -> str:
        if region in {REGION_GLOBAL, REGION_PENDING_GLOBAL}:
            return REGION_JAPAN
        if region in {REGION_JAPAN, REGION_PENDING_JAPAN}:
            return REGION_GLOBAL
        return REGION_UNKNOWN

    def parked_path(self, region: str) -> Path:
        if region == REGION_GLOBAL:
            return self.global_path
        if region == REGION_JAPAN:
            return self.japan_path
        raise ValueError("Parked path exists only for Global/Japan.")

    def _ensure_root(self) -> None:
        self.root_path.mkdir(parents=True, exist_ok=True)

    @staticmethod
    def _move_directory(source: Path, destination: Path) -> None:
        if not source.is_dir():
            raise FileNotFoundError(f"Source profile folder does not exist: {source}")
        if destination.exists():
            raise FileExistsError(f"Destination already exists: {destination}")
        source.rename(destination)

    @staticmethod
    def _is_empty_directory(path: Path) -> bool:
        if not path.is_dir():
            return False
        try:
            next(path.iterdir())
            return False
        except StopIteration:
            return True

    def _unique_unconfirmed_path(self, target: str) -> Path:
        suffix = "GLOBAL" if target == REGION_GLOBAL else "JP"
        base = self.root_path / f"MadokaExedra_UNCONFIRMED_{suffix}"
        if not base.exists():
            return base

        index = 2
        while True:
            candidate = self.root_path / f"MadokaExedra_UNCONFIRMED_{suffix}_{index}"
            if not candidate.exists():
                return candidate
            index += 1

    def begin_fresh_profile_setup(self, target: str) -> Result:
        if target not in {REGION_GLOBAL, REGION_JAPAN}:
            return Result(False, False, "Invalid target server.")

        if self.active_exists:
            return Result(False, False, "An active profile already exists.")

        if self.global_exists or self.japan_exists:
            return Result(
                False,
                False,
                "A saved profile already exists. Activate it before creating another profile.",
            )

        try:
            self._ensure_root()
            self.active_path.mkdir()
            self.save_region(self.pending_for(target))
            log(f"Fresh profile setup started: {target}.")
            return Result(
                True,
                True,
                f"A clean {target} profile folder was prepared. Launch the game, initialize it, close the game, then confirm setup.",
            )
        except Exception as exc:
            try:
                if self._is_empty_directory(self.active_path):
                    self.active_path.rmdir()
            except OSError:
                pass
            log(f"Fresh profile setup failed: {type(exc).__name__}: {exc}")
            return Result(False, False, f"Could not prepare the profile: {exc}")

    def activate_parked_profile(self, target: str) -> Result:
        if target not in {REGION_GLOBAL, REGION_JAPAN}:
            return Result(False, False, "Invalid target server.")

        if self.active_exists:
            return Result(False, False, "An active profile already exists.")

        source = self.parked_path(target)
        if not source.is_dir():
            return Result(False, False, f"No saved {target} profile was found.")

        try:
            self._move_directory(source, self.active_path)
            self.save_region(target)
            log(f"Parked profile activated: {target}.")
            return Result(True, False, f"{target} profile activated.")
        except Exception as exc:
            # If the move happened but state writing failed, put it back when safe.
            try:
                if self.active_path.is_dir() and not source.exists():
                    self._move_directory(self.active_path, source)
            except Exception:
                pass
            log(f"Parked profile activation failed: {type(exc).__name__}: {exc}")
            return Result(False, False, f"Could not activate {target}: {exc}")

    def switch_profile(self, target: str) -> Result:
        if target not in {REGION_GLOBAL, REGION_JAPAN}:
            return Result(False, False, "Invalid target server.")

        current = self.get_saved_region()

        if self.is_pending(current):
            return Result(False, False, "Finish or cancel the pending profile setup first.")

        if not self.active_exists:
            target_path = self.parked_path(target)
            if target_path.is_dir():
                return self.activate_parked_profile(target)

            if not self.global_exists and not self.japan_exists:
                return self.begin_fresh_profile_setup(target)

            return Result(
                False,
                False,
                "No active profile exists. Activate the existing saved profile first.",
            )

        if current == REGION_UNKNOWN:
            return Result(False, False, "Identify the active profile before switching.")

        if current == target:
            return Result(True, False, f"{target} is already the active profile.")

        current_parked = self.parked_path(current)
        target_parked = self.parked_path(target)

        if current_parked.exists():
            return Result(
                False,
                False,
                f"Cannot safely park the active {current} profile because {current_parked.name} already exists.",
            )

        parked_current = False
        restored_target = False
        created_pending = False

        try:
            self._ensure_root()

            self._move_directory(self.active_path, current_parked)
            parked_current = True

            if target_parked.is_dir():
                self._move_directory(target_parked, self.active_path)
                restored_target = True
                self.save_region(target)
                log(f"Profile switched: {current} -> {target}.")
                return Result(True, False, f"Switched to {target}.")

            self.active_path.mkdir()
            created_pending = True
            self.save_region(self.pending_for(target))
            log(f"Profile switch created pending target: {current} -> {target}.")
            return Result(
                True,
                True,
                f"No saved {target} profile existed, so a clean profile was prepared. Initialize it in-game and confirm setup.",
            )

        except Exception as exc:
            # Best-effort rollback. Never overwrite any existing folder.
            try:
                if restored_target and self.active_path.is_dir() and not target_parked.exists():
                    self._move_directory(self.active_path, target_parked)
                elif created_pending and self._is_empty_directory(self.active_path):
                    self.active_path.rmdir()

                if parked_current and current_parked.is_dir() and not self.active_path.exists():
                    self._move_directory(current_parked, self.active_path)

                self.save_region(current)
            except Exception as rollback_exc:
                log(
                    "Rollback also failed: "
                    f"{type(rollback_exc).__name__}: {rollback_exc}"
                )

            log(f"Profile switch failed: {type(exc).__name__}: {exc}")
            return Result(False, False, f"Profile switch failed: {exc}")

    def confirm_pending_profile(self) -> Result:
        current = self.get_saved_region()
        if not self.is_pending(current):
            return Result(False, False, "There is no pending profile setup.")

        if not self.active_exists:
            return Result(False, False, "The pending active profile folder is missing.")

        confirmed = self.confirmed_from_pending(current)
        try:
            self.save_region(confirmed)
            log(f"Pending profile confirmed: {confirmed}.")
            return Result(True, False, f"{confirmed} profile setup confirmed.")
        except Exception as exc:
            log(f"Pending confirmation failed: {type(exc).__name__}: {exc}")
            return Result(False, False, f"Could not confirm setup: {exc}")

    def cancel_pending_profile(self) -> Result:
        current = self.get_saved_region()
        if not self.is_pending(current):
            return Result(False, False, "There is no pending profile setup.")

        target = self.confirmed_from_pending(current)
        previous = self.opposite(current)

        backup_path: Optional[Path] = None

        try:
            if self.active_exists:
                if self._is_empty_directory(self.active_path):
                    self.active_path.rmdir()
                else:
                    backup_path = self._unique_unconfirmed_path(target)
                    self._move_directory(self.active_path, backup_path)

            previous_path = self.parked_path(previous)
            if previous_path.is_dir() and not self.active_path.exists():
                self._move_directory(previous_path, self.active_path)
                self.save_region(previous)
                log(
                    f"Pending {target} setup cancelled; restored {previous}. "
                    f"Unconfirmed backup: {backup_path if backup_path else 'none'}"
                )

                message = f"Cancelled {target} setup and restored {previous}."
                if backup_path:
                    message += f" The unconfirmed profile was preserved as {backup_path.name}."
                return Result(True, False, message)

            self.save_region(REGION_UNKNOWN)
            log(
                f"Pending {target} setup cancelled; no previous parked profile was available. "
                f"Unconfirmed backup: {backup_path if backup_path else 'none'}"
            )

            message = f"Cancelled {target} setup."
            if backup_path:
                message += f" The unconfirmed profile was preserved as {backup_path.name}."
            return Result(True, False, message)

        except Exception as exc:
            log(f"Pending cancellation failed: {type(exc).__name__}: {exc}")
            return Result(
                False,
                False,
                f"Could not safely cancel the pending setup: {exc}",
            )

    def reidentify(self, target: str) -> Result:
        if target not in {REGION_GLOBAL, REGION_JAPAN}:
            return Result(False, False, "Invalid target server.")

        if not self.active_exists:
            return Result(False, False, "No active profile exists.")

        current = self.get_saved_region()
        if self.is_pending(current):
            return Result(False, False, "Finish or cancel the pending setup first.")

        if self.parked_path(target).exists():
            return Result(
                False,
                False,
                f"Cannot identify the active profile as {target}: a parked {target} profile already exists.",
            )

        try:
            self.save_region(target)
            log(f"Active profile re-identified: {current} -> {target}.")
            return Result(True, False, f"Active profile identified as {target}.")
        except Exception as exc:
            log(f"Re-identification failed: {type(exc).__name__}: {exc}")
            return Result(False, False, f"Could not update identification: {exc}")


def clear_screen() -> None:
    os.system("cls")


def pause() -> None:
    input("\nPress Enter to continue...")


def print_result(result: Result) -> None:
    prefix = "[OK]" if result.success else "[!]"
    print(f"\n{prefix} {result.message}")


def profile_label(region: str) -> str:
    labels = {
        REGION_UNKNOWN: "Not identified",
        REGION_GLOBAL: "Global",
        REGION_JAPAN: "Japan",
        REGION_PENDING_GLOBAL: "Global (setup pending)",
        REGION_PENDING_JAPAN: "Japan (setup pending)",
    }
    return labels.get(region, region)


def show_header(manager: ProfileManager) -> None:
    current = manager.get_saved_region()
    game = "RUNNING - profile operations locked" if is_game_running() else "Not running"

    print("=" * 64)
    print(f"  {APP_NAME}  v{APP_VERSION}")
    print("=" * 64)
    print(f"Current profile : {profile_label(current)}")
    print(f"Game status     : {game}")
    print(
        "Saved profiles  : "
        f"Global={'Yes' if manager.global_exists else 'No'} | "
        f"Japan={'Yes' if manager.japan_exists else 'No'}"
    )
    print("-" * 64)


def prompt_server(prompt: str = "Choose server") -> str:
    print(f"\n{prompt}:")
    print("  [1] Global")
    print("  [2] Japan")
    print("  [0] Cancel")
    choice = input("> ").strip()
    if choice == "1":
        return REGION_GLOBAL
    if choice == "2":
        return REGION_JAPAN
    return REGION_UNKNOWN


def actual_server_switch(manager: ProfileManager, target: str) -> bool:
    current = manager.get_saved_region()
    return (
        manager.active_exists
        and current in {REGION_GLOBAL, REGION_JAPAN}
        and target in {REGION_GLOBAL, REGION_JAPAN}
        and current != target
    )


def account_link_confirmation(manager: ProfileManager) -> bool:
    if not manager.get_show_account_link_warning():
        return True

    print("\n[!] BEFORE SWITCHING SERVERS")
    print("    Remember to link your account so you do not lose access to progress.")
    print("    [C] Continue")
    print("    [D] Continue and do not show this popup again")
    print("    [X] Cancel")

    while True:
        choice = input("> ").strip().lower()
        if choice in {"c", "continue"}:
            return True
        if choice in {"d", "dont", "don't"}:
            try:
                manager.set_show_account_link_warning(False)
                log("Account link reminder disabled from Python CLI.")
            except OSError as exc:
                print(f"[!] Could not save reminder preference: {exc}")
            return True
        if choice in {"x", "cancel", "0"}:
            return False


def handle_target(manager: ProfileManager, target: str) -> None:
    if is_game_running():
        print_result(Result(False, False, "Close Magia Exedra before modifying profiles."))
        return

    if actual_server_switch(manager, target) and not account_link_confirmation(manager):
        print("\nSwitch cancelled.")
        return

    result = manager.switch_profile(target)
    print_result(result)

    if result.success and result.created_new_profile:
        print("\nNext:")
        print("  1. Launch Magia Exedra.")
        print("  2. Initialize the requested server/profile.")
        print("  3. Close Magia Exedra.")
        print("  4. Return here and choose 'Finish/cancel pending setup'.")
        answer = input("\nLaunch via Steam now? [y/N] ").strip().lower()
        if answer == "y":
            print_result(launch_game())


def resolve_pending(manager: ProfileManager) -> None:
    current = manager.get_saved_region()
    if not manager.is_pending(current):
        print("\n[!] There is no pending profile setup.")
        return

    while True:
        clear_screen()
        show_header(manager)
        print("PENDING PROFILE SETUP")
        print("  [1] Launch Magia Exedra via Steam")
        print("  [2] Confirm setup")
        print("  [3] Cancel setup")
        print("  [0] Back")
        choice = input("> ").strip()

        if choice == "0":
            return

        if choice == "1":
            print_result(launch_game())
            pause()
            continue

        if choice in {"2", "3"} and is_game_running():
            print_result(
                Result(
                    False,
                    False,
                    "Close Magia Exedra before confirming or cancelling setup.",
                )
            )
            pause()
            continue

        if choice == "2":
            print_result(manager.confirm_pending_profile())
            pause()
            return

        if choice == "3":
            print(
                "\nCancelling never deletes a non-empty unconfirmed profile. "
                "It will be preserved with an UNCONFIRMED name."
            )
            confirm = input("Cancel this setup? [y/N] ").strip().lower()
            if confirm == "y":
                print_result(manager.cancel_pending_profile())
                pause()
                return


def reidentify(manager: ProfileManager) -> None:
    if is_game_running():
        print_result(Result(False, False, "Close Magia Exedra before changing identification."))
        return

    target = prompt_server("Identify the active profile as")
    if target == REGION_UNKNOWN:
        return
    print_result(manager.reidentify(target))


def show_information(manager: ProfileManager) -> None:
    print("\nPROFILE INFORMATION")
    print(f"  Root              : {manager.root_path}")
    print(f"  Active            : {manager.active_path}")
    print(f"  Global parked     : {manager.global_path}")
    print(f"  Japan parked      : {manager.japan_path}")
    print(f"  State file        : {manager.state_path}")
    print(f"  Logs              : {LOG_DIR}")
    print(f"  Saved state       : {manager.get_saved_region()}")
    print(
        "  Account reminder  : "
        f"{'Enabled' if manager.get_show_account_link_warning() else 'Disabled'}"
    )



def show_startup_notice() -> None:
    clear_screen()

    print("=" * 64)
    print(f"  {APP_NAME}  v{APP_VERSION}")
    print("=" * 64)
    print()
    print("IMPORTANT INFORMATION")
    print()
    print("This is an unofficial fan-made utility for switching between")
    print("local Magia Exedra Global and Japan profiles.")
    print()
    print("HOW IT WORKS")
    print("  - It manages folders under:")
    print(r"    %USERPROFILE%\AppData\LocalLow\Aniplex")
    print("  - It switches profiles by safely renaming/moving the")
    print("    MadokaExedra profile folder.")
    print("  - Existing profile folders are never intentionally overwritten.")
    print()
    print("WHAT IT DOES NOT DO")
    print("  - It does not edit the contents of your save/profile files.")
    print("  - It does not inject code into Magia Exedra.")
    print("  - It does not modify the game executable.")
    print("  - It does not bypass authentication, networking, anti-cheat,")
    print("    or server systems.")
    print("  - It does not upload or transmit your account/profile data.")
    print()
    print("SAFETY")
    print("  - Always close Magia Exedra before switching profiles.")
    print("  - Link your account before switching servers.")
    print("  - Do not manually rename/delete profile folders while a switch")
    print("    or setup is in progress.")
    print("  - Backups are recommended when experimenting with local files.")
    print()
    print("CREDITS")
    print("  Created by EmiiBytee.")
    print("  Python edition uses only the Python standard library.")
    print()
    print("UNOFFICIAL PROJECT NOTICE")
    print("  Not affiliated with, endorsed by, or sponsored by Aniplex or")
    print("  the developers/publishers of Magia Exedra.")
    print()
    input("Press Enter to continue...")

def startup_check(manager: ProfileManager) -> None:
    current = manager.get_saved_region()

    if manager.active_exists and current == REGION_UNKNOWN:
        clear_screen()
        show_header(manager)
        print("An existing MadokaExedra profile was found, but its server is unknown.")
        target = prompt_server("Which server does the active profile belong to?")
        if target != REGION_UNKNOWN:
            print_result(manager.reidentify(target))
            pause()
        return

    if not manager.active_exists and (manager.global_exists or manager.japan_exists):
        clear_screen()
        show_header(manager)
        print("Saved profile data exists, but no active MadokaExedra folder is present.")

        choices = []
        if manager.global_exists:
            choices.append(REGION_GLOBAL)
        if manager.japan_exists:
            choices.append(REGION_JAPAN)

        if len(choices) == 1:
            target = choices[0]
            answer = input(f"\nActivate the saved {target} profile now? [Y/n] ").strip().lower()
            if answer in {"", "y", "yes"}:
                print_result(manager.activate_parked_profile(target))
                pause()
        else:
            target = prompt_server("Which saved profile should be activated?")
            if target != REGION_UNKNOWN:
                print_result(manager.activate_parked_profile(target))
                pause()


def main() -> int:
    _require_windows()

    try:
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    except (AttributeError, OSError):
        pass

    manager = ProfileManager()
    manager._ensure_root()

    log(f"Application started. Version {APP_VERSION}.")
    show_startup_notice()
    startup_check(manager)

    while True:
        clear_screen()
        show_header(manager)

        print("[1] Use / switch to Global")
        print("[2] Use / switch to Japan")
        print("[3] Launch Magia Exedra")
        print("[4] Re-identify active profile")
        print("[5] Finish / cancel pending setup")
        print("[6] Show profile information")
        print("[7] Open profile folder")
        print("[8] Open logs folder")
        print("[9] Toggle account link reminder")
        print("[0] Exit")

        choice = input("\n> ").strip()

        if choice == "0":
            log("Application closed.")
            return 0

        if choice == "1":
            handle_target(manager, REGION_GLOBAL)
            pause()
        elif choice == "2":
            handle_target(manager, REGION_JAPAN)
            pause()
        elif choice == "3":
            print_result(launch_game())
            pause()
        elif choice == "4":
            reidentify(manager)
            pause()
        elif choice == "5":
            resolve_pending(manager)
        elif choice == "6":
            show_information(manager)
            pause()
        elif choice == "7":
            print_result(open_path(manager.root_path))
            pause()
        elif choice == "8":
            print_result(open_path(LOG_DIR))
            pause()
        elif choice == "9":
            new_value = not manager.get_show_account_link_warning()
            try:
                manager.set_show_account_link_warning(new_value)
                log(f"Account link reminder {'enabled' if new_value else 'disabled'} from Python CLI.")
                print(
                    "\n[OK] Account link reminder is now "
                    f"{'enabled' if new_value else 'disabled'}."
                )
            except OSError as exc:
                print(f"\n[!] Could not save preference: {exc}")
            pause()


if __name__ == "__main__":
    with SingleInstance(MUTEX_NAME):
        raise SystemExit(main())
