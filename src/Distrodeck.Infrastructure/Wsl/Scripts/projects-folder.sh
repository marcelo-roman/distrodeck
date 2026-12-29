ROOT=$(printf %s "$ROOT" | base64 -d)
case $ROOT in "~/"*) ROOT=$HOME/${ROOT#??} ;; esac
