# In fish, \\ inside single quotes is one backslash; in the other shells it is two. The app only knows the way of the others.
from_fish() { sed "s/'\\\\''/$MARK/g; s/\\\\\\\\/\\\\/g; s/$MARK/'\\\\''/g"; }
to_fish() { sed "s/'\\\\''/$MARK/g; s/\\\\/\\\\\\\\/g; s/$MARK/'\\\\''/g"; }
MARK=$(printf '\001')
