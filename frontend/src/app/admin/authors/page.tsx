import { NamedCrud } from "@/components/NamedCrud";

export default function Page() {
  return <NamedCrud title="Tác giả" path="authors" columns={[{ key: "name", label: "Tên" }]}
    fields={[{ name: "name", label: "Tên", required: true }, { name: "bio", label: "Giới thiệu" }]} />;
}
