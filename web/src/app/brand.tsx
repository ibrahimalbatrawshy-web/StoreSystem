import Image from "next/image";

export function Brand() {
  return (
    <Image
      src="/dokkanji.png"
      className="dokkanji-logo"
      alt="دكّانجي | Dokkanji"
      width={620}
      height={238}
      unoptimized
      loading="eager"
    />
  );
}
