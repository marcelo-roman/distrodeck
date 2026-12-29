S=${DISTRODECK_SHELL:-$(grep "^$(id -un):" /etc/passwd 2>/dev/null | cut -d: -f7)}
[ -n "$S" ] || S=${SHELL:-/bin/sh}
FLAGS=-ic
OTHER=
case ${S##*/} in
  bash | zsh | fish | sh | ash | dash | busybox | *ksh*) [ -x "$S" ] || S=/bin/sh ;;
  nologin | false) S=/bin/sh ;;
  *) OTHER=${S##*/}; S=$(command -v bash || echo /bin/sh) ;;
esac
case ${S##*/} in
  zsh)
    ALIASES=~/.config/aliases.zsh
    # Only zsh itself knows where its files are: ~/.zshenv may set ZDOTDIR.
    RC=$("$S" -c 'printf "\n%s" "${ZDOTDIR:-$HOME}"' 2>/dev/null </dev/null | tail -n 1)/.zshrc
    [ -d "${RC%/*}" ] && [ "$RC" != /.zshrc ] || RC=~/.zshrc
    ;;
  bash) ALIASES=~/.bash_aliases; RC=~/.bashrc ;;
  fish)
    # XDG_CONFIG_HOME may move this folder.
    # shellcheck disable=SC2016 # fish expands it
    folder=$("$S" -c 'printf "\n%s" "$__fish_config_dir"' 2>/dev/null </dev/null | tail -n 1)
    ALIASES=${folder:-$HOME/.config/fish}/conf.d/aliases.fish
    RC=
    ;;
  # The others only read a file when they start as the login shell, which is how WSL opens them.
  *) ALIASES=~/.config/aliases.sh; RC=~/.profile; FLAGS=-lic ;;
esac
