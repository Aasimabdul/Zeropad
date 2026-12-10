#!/bin/sh
# Installs the zeropad binary for the current user and, with sudo, the /dev/uinput permission rule.
# Run it from the folder you unpacked. Nothing is changed outside the paths printed below.
set -eu
here=$(cd "$(dirname "$0")" && pwd)

bin="$HOME/.local/bin"
unit="$HOME/.config/systemd/user"

echo "Installing zeropad to $bin"
mkdir -p "$bin"
install -m 755 "$here/zeropad" "$bin/zeropad"

echo "Installing the user service to $unit (not started)"
mkdir -p "$unit"
install -m 644 "$here/zeropad.service" "$unit/zeropad.service"

echo
echo "Next step needs administrator rights. It will:"
echo "  - copy 70-zeropad-uinput.rules to /etc/udev/rules.d/"
echo "  - make the uinput kernel module load at boot (/etc/modules-load.d/zeropad.conf)"
echo "  - load the module now and reload udev rules"
printf "Continue? [y/N] "
read -r answer
case "$answer" in
  y|Y|yes|YES) ;;
  *) echo "Skipped. Without this rule zeropad cannot create the virtual controller."; exit 0 ;;
esac

sudo install -m 644 "$here/70-zeropad-uinput.rules" /etc/udev/rules.d/70-zeropad-uinput.rules
echo uinput | sudo tee /etc/modules-load.d/zeropad.conf >/dev/null
sudo modprobe uinput
sudo udevadm control --reload-rules
sudo udevadm trigger --subsystem-match=misc
echo
echo "Done. Log out and back in once if zeropad still reports no permission for /dev/uinput."
echo "Run: zeropad          (full-screen view)"
echo "Or:  systemctl --user enable --now zeropad     (runs in the background)"
